#!/usr/bin/env python3
"""Preview or permanently delete messages from a QQ Mail account via IMAP."""

from __future__ import annotations

import argparse
import base64
import binascii
from dataclasses import dataclass
import getpass
import imaplib
import os
import re
import ssl
import sys
from collections.abc import Iterable, Iterator, Sequence


DEFAULT_HOST = "imap.qq.com"
DEFAULT_PORT = 993
DEFAULT_TIMEOUT_SECONDS = 30.0
DEFAULT_BATCH_SIZE = 500
LIST_LINE_RE = re.compile(
    rb"^\((?P<flags>[^)]*)\)\s+"
    rb"(?P<delimiter>NIL|\"(?:\\.|[^\"])*\")\s+"
    rb"(?P<name>.+)$"
)
LITERAL_SUFFIX_RE = re.compile(rb"\{(?P<size>\d+)\}$")


class MailCleanupError(RuntimeError):
    """Raised when an IMAP response cannot be handled safely."""


@dataclass(frozen=True)
class MailFolder:
    """A selectable or virtual mailbox returned by IMAP LIST."""

    wire_name: str
    display_name: str
    flags: frozenset[str]

    @property
    def selectable(self) -> bool:
        """Return whether the server permits SELECT on this mailbox."""

        return "\\noselect" not in self.flags


@dataclass(frozen=True)
class FolderPreview:
    """A stable UID snapshot captured during a read-only mailbox preview."""

    folder: MailFolder
    message_count: int | None
    uid_validity: str | None = None
    uids: tuple[str, ...] = ()
    error: str | None = None


@dataclass(frozen=True)
class DeleteResult:
    """The outcome of deleting one stable UID snapshot from a mailbox."""

    folder: MailFolder
    requested: int
    deleted: int | None
    snapshot_remaining: int | None
    folder_remaining: int | None
    error: str | None = None


def decode_modified_utf7(value: str) -> str:
    """Decode the modified UTF-7 encoding used by traditional IMAP servers."""

    output: list[str] = []
    index = 0
    while index < len(value):
        ampersand = value.find("&", index)
        if ampersand < 0:
            output.append(value[index:])
            break
        output.append(value[index:ampersand])
        end = value.find("-", ampersand)
        if end < 0:
            raise MailCleanupError(f"Invalid modified UTF-7 mailbox name: {value!r}")
        encoded = value[ampersand + 1 : end]
        if not encoded:
            output.append("&")
        else:
            standard_base64 = encoded.replace(",", "/")
            standard_base64 += "=" * (-len(standard_base64) % 4)
            try:
                decoded = base64.b64decode(standard_base64, validate=True)
                output.append(decoded.decode("utf-16-be"))
            except (binascii.Error, UnicodeDecodeError) as exc:
                raise MailCleanupError(
                    f"Invalid modified UTF-7 mailbox name: {value!r}"
                ) from exc
        index = end + 1
    return "".join(output)


def _quote_imap_string(value: bytes) -> bytes:
    """Convert an IMAP literal into a safe quoted-string token."""

    escaped = value.replace(b"\\", b"\\\\").replace(b'"', b'\\"')
    return b'"' + escaped + b'"'


def _coalesce_list_item(item: object) -> bytes:
    """Normalize one imaplib LIST item, including a possible literal name."""

    if isinstance(item, bytes):
        return item
    if isinstance(item, tuple) and len(item) == 2:
        prefix, literal = item
        if isinstance(prefix, bytes) and isinstance(literal, bytes):
            match = LITERAL_SUFFIX_RE.search(prefix)
            if match is None or int(match.group("size")) != len(literal):
                raise MailCleanupError(f"Unsupported IMAP LIST response: {item!r}")
            return prefix[: match.start()] + _quote_imap_string(literal)
    raise MailCleanupError(f"Unsupported IMAP LIST response: {item!r}")


def _unquote_mailbox_name(token: bytes) -> bytes:
    """Return the mailbox bytes represented by an IMAP atom or quoted string."""

    if token.startswith(b'"'):
        if len(token) < 2 or not token.endswith(b'"'):
            raise MailCleanupError(f"Malformed quoted mailbox name: {token!r}")
        value = token[1:-1]
        output = bytearray()
        index = 0
        while index < len(value):
            if value[index] == 0x5C:
                index += 1
                if index >= len(value):
                    raise MailCleanupError(f"Malformed quoted mailbox name: {token!r}")
            output.append(value[index])
            index += 1
        return bytes(output)
    if token.upper() == b"NIL":
        raise MailCleanupError("The IMAP server returned a NIL mailbox name")
    return token


def parse_list_item(item: object) -> MailFolder:
    """Parse one LIST response while preserving its server-safe wire token."""

    line = _coalesce_list_item(item)
    match = LIST_LINE_RE.match(line)
    if match is None:
        raise MailCleanupError(f"Unsupported IMAP LIST response: {line!r}")

    name_token = match.group("name")
    if b"\r" in name_token or b"\n" in name_token:
        raise MailCleanupError("Mailbox name contains a prohibited newline")
    try:
        wire_name = name_token.decode("ascii")
        encoded_name = _unquote_mailbox_name(name_token).decode("ascii")
    except UnicodeDecodeError as exc:
        raise MailCleanupError(
            "The server returned a non-ASCII mailbox name without IMAP UTF-7"
        ) from exc

    flags = frozenset(
        flag.decode("ascii").casefold()
        for flag in match.group("flags").split()
    )
    return MailFolder(
        wire_name=wire_name,
        display_name=decode_modified_utf7(encoded_name),
        flags=flags,
    )


def list_folders(client: imaplib.IMAP4_SSL) -> list[MailFolder]:
    """Return every mailbox exposed by the account's IMAP namespace."""

    response, data = client.list()
    if response != "OK" or data is None:
        raise MailCleanupError(f"IMAP LIST failed: {response} {data!r}")

    folders = [parse_list_item(item) for item in data if item is not None]
    if not folders:
        raise MailCleanupError("The IMAP server returned no mailboxes")
    return folders


def _parse_select_count(response: str, data: Sequence[bytes | None]) -> int:
    """Extract the EXISTS count from a successful SELECT response."""

    if response != "OK" or not data or data[0] is None:
        raise MailCleanupError(f"IMAP SELECT failed: {response} {data!r}")
    try:
        count = int(data[0])
    except (TypeError, ValueError) as exc:
        raise MailCleanupError(f"Invalid IMAP message count: {data[0]!r}") from exc
    if count < 0:
        raise MailCleanupError(f"Invalid IMAP message count: {count}")
    return count


def _try_unselect(client: imaplib.IMAP4_SSL) -> None:
    """Leave the selected mailbox without expunging any messages."""

    try:
        client.unselect()
    except (imaplib.IMAP4.error, OSError):
        pass


def _read_uid_validity(client: imaplib.IMAP4_SSL) -> str:
    """Read the selected mailbox UIDVALIDITY required to validate a UID snapshot."""

    response, data = client.response("UIDVALIDITY")
    if response != "UIDVALIDITY" or not data or data[0] is None:
        raise MailCleanupError(f"IMAP UIDVALIDITY is unavailable: {response} {data!r}")
    value = data[0]
    if not isinstance(value, bytes):
        raise MailCleanupError(f"Invalid IMAP UIDVALIDITY: {value!r}")
    token = value.split(maxsplit=1)[0]
    if not token.isdigit() or int(token) <= 0:
        raise MailCleanupError(f"Invalid IMAP UIDVALIDITY: {value!r}")
    return token.decode("ascii")


def preview_folder(client: imaplib.IMAP4_SSL, folder: MailFolder) -> FolderPreview:
    """Capture mailbox UIDs without setting flags or deleting messages."""

    if not folder.selectable:
        return FolderPreview(
            folder=folder,
            message_count=None,
            error="Mailbox has the \\Noselect flag",
        )
    try:
        response, data = client.select(folder.wire_name, readonly=True)
        _parse_select_count(response, data)
        uid_validity = _read_uid_validity(client)
        uids = tuple(_search_uids(client, "ALL"))
        if len(uids) != len(set(uids)):
            raise MailCleanupError("The IMAP server returned duplicate UIDs")
        return FolderPreview(
            folder=folder,
            message_count=len(uids),
            uid_validity=uid_validity,
            uids=uids,
        )
    except (imaplib.IMAP4.error, MailCleanupError, OSError) as exc:
        return FolderPreview(folder=folder, message_count=None, error=str(exc))
    finally:
        _try_unselect(client)


def preview_folders(
    client: imaplib.IMAP4_SSL, folders: Iterable[MailFolder]
) -> list[FolderPreview]:
    """Preview all supplied mailboxes independently so failures remain visible."""

    return [preview_folder(client, folder) for folder in folders]


def _search_uids(client: imaplib.IMAP4_SSL, criterion: str) -> list[str]:
    """Return validated UIDs matching one server-side search criterion."""

    response, data = client.uid("SEARCH", None, criterion)
    if response != "OK" or data is None:
        raise MailCleanupError(
            f"IMAP UID SEARCH {criterion} failed: {response} {data!r}"
        )
    raw = b" ".join(part for part in data if isinstance(part, bytes))
    uids: list[str] = []
    for token in raw.split():
        if not token.isdigit():
            raise MailCleanupError(f"Invalid UID returned by server: {token!r}")
        uids.append(token.decode("ascii"))
    return uids


def _batched(values: Sequence[str], batch_size: int) -> Iterator[Sequence[str]]:
    """Yield bounded UID batches to keep IMAP command lines manageable."""

    for start in range(0, len(values), batch_size):
        yield values[start : start + batch_size]


def _clear_snapshot_deleted_flags(
    client: imaplib.IMAP4_SSL,
    uids: Sequence[str],
    batch_size: int,
) -> str | None:
    """Best-effort clear deletion flags after precise UID EXPUNGE fails."""

    failures: list[str] = []
    for batch in _batched(tuple(dict.fromkeys(uids)), batch_size):
        response, data = client.uid(
            "STORE", ",".join(batch), "-FLAGS.SILENT", r"(\Deleted)"
        )
        if response != "OK":
            failures.append(f"{','.join(batch)}: {response} {data!r}")
    if failures:
        return "rollback failed for UID set(s): " + "; ".join(failures)
    return None


def _supports_uidplus(client: imaplib.IMAP4_SSL) -> bool:
    """Refresh capabilities and check precise UID EXPUNGE support after login."""

    response, data = client.capability()
    if response != "OK" or data is None:
        return False
    names: set[str] = set()
    for item in data:
        if isinstance(item, bytes):
            names.update(
                token.decode("ascii", errors="ignore").upper()
                for token in item.split()
            )
    return "UIDPLUS" in names


def delete_folder_messages(
    client: imaplib.IMAP4_SSL,
    snapshot: FolderPreview,
    batch_size: int = DEFAULT_BATCH_SIZE,
) -> DeleteResult:
    """Permanently delete only the UIDs approved in one preview snapshot."""

    folder = snapshot.folder
    if not folder.selectable:
        return DeleteResult(
            folder, 0, 0, 0, None, "Mailbox has the \\Noselect flag"
        )
    if snapshot.error or snapshot.uid_validity is None:
        return DeleteResult(folder, 0, 0, 0, None, "Mailbox snapshot is unavailable")
    try:
        supports_uidplus = _supports_uidplus(client)
    except (imaplib.IMAP4.error, OSError) as exc:
        return DeleteResult(
            folder,
            len(snapshot.uids),
            0,
            len(snapshot.uids),
            None,
            f"IMAP CAPABILITY failed; deletion was blocked: {exc}",
        )
    if not supports_uidplus:
        return DeleteResult(
            folder,
            len(snapshot.uids),
            0,
            len(snapshot.uids),
            None,
            "Server does not advertise UIDPLUS; precise deletion was blocked",
        )

    requested = len(snapshot.uids)
    deleted: int | None = None
    snapshot_remaining: int | None = None
    folder_remaining: int | None = None
    errors: list[str] = []
    selected = False
    try:
        response, data = client.select(folder.wire_name, readonly=False)
        _parse_select_count(response, data)
        selected = True
        current_uid_validity = _read_uid_validity(client)
        if current_uid_validity != snapshot.uid_validity:
            raise MailCleanupError(
                "Mailbox UIDVALIDITY changed after preview; deletion was blocked"
            )

        for batch in _batched(snapshot.uids, batch_size):
            uid_set = ",".join(batch)
            command_exception = False
            try:
                response, store_data = client.uid(
                    "STORE", uid_set, "+FLAGS.SILENT", r"(\Deleted)"
                )
                if response != "OK":
                    errors.append(
                        f"IMAP UID STORE failed for {uid_set}: "
                        f"{response} {store_data!r}"
                    )
            except (imaplib.IMAP4.error, OSError) as store_exc:
                errors.append(f"IMAP UID STORE raised for {uid_set}: {store_exc}")
                command_exception = True

            expunge_failed = False
            try:
                response, expunge_data = client.uid("EXPUNGE", uid_set)
                if response != "OK":
                    errors.append(
                        f"IMAP UID EXPUNGE failed for {uid_set}: "
                        f"{response} {expunge_data!r}"
                    )
                    expunge_failed = True
            except (imaplib.IMAP4.error, OSError) as expunge_exc:
                errors.append(
                    f"IMAP UID EXPUNGE raised for {uid_set}: {expunge_exc}"
                )
                expunge_failed = True
                command_exception = True

            if expunge_failed:
                try:
                    rollback_error = _clear_snapshot_deleted_flags(
                        client, batch, batch_size
                    )
                except (imaplib.IMAP4.error, OSError) as rollback_exc:
                    rollback_error = f"rollback raised an error: {rollback_exc}"
                if rollback_error:
                    errors.append(
                        f"{rollback_error}; some approved snapshot messages may "
                        "still carry the \\Deleted flag"
                    )
                    command_exception = True
            if command_exception:
                break
    except (imaplib.IMAP4.error, MailCleanupError, OSError) as exc:
        errors.append(str(exc))
    finally:
        if selected:
            _try_unselect(client)

    try:
        response, data = client.select(folder.wire_name, readonly=True)
        _parse_select_count(response, data)
        current_uid_validity = _read_uid_validity(client)
        if current_uid_validity != snapshot.uid_validity:
            raise MailCleanupError(
                "Mailbox UIDVALIDITY changed before deletion verification"
            )
        remaining_uids = set(_search_uids(client, "ALL"))
        snapshot_remaining = sum(uid in remaining_uids for uid in snapshot.uids)
        folder_remaining = len(remaining_uids)
        deleted = requested - snapshot_remaining
    except (imaplib.IMAP4.error, MailCleanupError, OSError) as exc:
        errors.append(f"Deletion verification failed: {exc}")
    finally:
        _try_unselect(client)

    if snapshot_remaining:
        errors.append(
            f"{snapshot_remaining} approved snapshot message(s) remain"
        )
    if folder_remaining and snapshot_remaining == 0:
        errors.append(
            f"{folder_remaining} unapproved message(s) remain; they arrived after preview"
        )
    error = "; ".join(errors) if errors else None
    return DeleteResult(
        folder,
        requested,
        deleted,
        snapshot_remaining,
        folder_remaining,
        error,
    )


def _select_requested_folders(
    folders: Sequence[MailFolder], requested_names: Sequence[str]
) -> list[MailFolder]:
    """Resolve optional exact display-name filters without guessing."""

    selectable = [folder for folder in folders if folder.selectable]
    if not selectable:
        raise MailCleanupError("The IMAP server returned no selectable mailboxes")
    if not requested_names:
        return selectable

    by_name: dict[str, list[MailFolder]] = {}
    for folder in selectable:
        by_name.setdefault(folder.display_name.casefold(), []).append(folder)

    selected: list[MailFolder] = []
    missing: list[str] = []
    for name in requested_names:
        matches = by_name.get(name.casefold(), [])
        if len(matches) == 1:
            if matches[0] not in selected:
                selected.append(matches[0])
        elif len(matches) > 1:
            raise MailCleanupError(f"Mailbox name is ambiguous: {name!r}")
        else:
            missing.append(name)
    if missing:
        raise MailCleanupError(f"Mailbox not found: {', '.join(missing)}")
    return selected


def _read_account(explicit_address: str | None) -> str:
    """Read and minimally validate the QQ Mail account identifier."""

    address = explicit_address or os.environ.get("QQ_MAIL_ADDRESS")
    if not address:
        address = input("QQ Mail address: ").strip()
    if not address or any(char.isspace() for char in address) or "@" not in address:
        raise MailCleanupError("A valid mailbox address is required")
    return address


def _read_auth_code() -> str:
    """Read the QQ Mail authorization code without exposing it in argv."""

    auth_code = os.environ.get("QQ_MAIL_AUTH_CODE")
    if auth_code is None:
        auth_code = getpass.getpass("QQ Mail IMAP authorization code: ")
    if not auth_code:
        raise MailCleanupError("The QQ Mail IMAP authorization code is required")
    return auth_code


def _confirm_execution(address: str, supplied_confirmation: str | None) -> None:
    """Require a second account-specific confirmation before any deletion."""

    expected = address.casefold()
    if supplied_confirmation is None:
        if not sys.stdin.isatty():
            raise MailCleanupError(
                "Non-interactive deletion requires --confirm-account ADDRESS"
            )
        print("WARNING: This permanently deletes the listed IMAP messages.")
        supplied_confirmation = input(
            f"Type the full mailbox address ({address}) to continue: "
        ).strip()
    if supplied_confirmation.casefold() != expected:
        raise MailCleanupError("Confirmation did not match the mailbox address")


def _build_parser() -> argparse.ArgumentParser:
    """Build the command-line interface."""

    parser = argparse.ArgumentParser(
        description=(
            "Preview or permanently delete QQ Mail messages from every selectable "
            "IMAP folder. File Transfer Station and cloud-drive files are not included."
        )
    )
    parser.add_argument(
        "--address",
        help="QQ Mail address (or set QQ_MAIL_ADDRESS)",
    )
    parser.add_argument(
        "--folder",
        action="append",
        default=[],
        metavar="NAME",
        help="limit work to an exact folder display name; may be repeated",
    )
    parser.add_argument(
        "--execute",
        action="store_true",
        help="permanently delete the previewed messages; default is preview only",
    )
    parser.add_argument(
        "--confirm-account",
        metavar="ADDRESS",
        help="account-specific confirmation for non-interactive --execute",
    )
    parser.add_argument("--host", default=DEFAULT_HOST, help=argparse.SUPPRESS)
    parser.add_argument("--port", type=int, default=DEFAULT_PORT, help=argparse.SUPPRESS)
    parser.add_argument(
        "--timeout",
        type=float,
        default=DEFAULT_TIMEOUT_SECONDS,
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--batch-size",
        type=int,
        default=DEFAULT_BATCH_SIZE,
        help=argparse.SUPPRESS,
    )
    return parser


def _validate_arguments(args: argparse.Namespace) -> None:
    """Reject unsafe or nonsensical command-line values before connecting."""

    if not 1 <= args.port <= 65535:
        raise MailCleanupError("Port must be between 1 and 65535")
    if not 1 <= args.timeout <= 300:
        raise MailCleanupError("Timeout must be between 1 and 300 seconds")
    if not 1 <= args.batch_size <= 5000:
        raise MailCleanupError("Batch size must be between 1 and 5000")
    if args.confirm_account and not args.execute:
        raise MailCleanupError("--confirm-account is valid only with --execute")


def _print_preview(
    previews: Sequence[FolderPreview], heading: str = "IMAP mailbox preview:"
) -> None:
    """Print mailbox counts and any folder-specific access failures."""

    print(f"\n{heading}")
    for preview in previews:
        if preview.error:
            print(f"  [ERROR] {preview.folder.display_name}: {preview.error}")
        else:
            print(f"  {preview.folder.display_name}: {preview.message_count} message(s)")
    total = sum(item.message_count or 0 for item in previews)
    failures = sum(item.error is not None for item in previews)
    print(f"Total visible messages: {total}; folder errors: {failures}")


def _connect(args: argparse.Namespace, address: str, auth_code: str) -> imaplib.IMAP4_SSL:
    """Open a verified TLS connection and authenticate with an authorization code."""

    context = ssl.create_default_context()
    client = imaplib.IMAP4_SSL(
        args.host,
        args.port,
        ssl_context=context,
        timeout=args.timeout,
    )
    try:
        response, data = client.login(address, auth_code)
        if response != "OK":
            raise MailCleanupError(f"IMAP LOGIN failed: {response} {data!r}")
    except Exception:
        try:
            client.logout()
        except (imaplib.IMAP4.error, OSError):
            pass
        raise
    return client


def run(argv: Sequence[str] | None = None) -> int:
    """Run preview or deletion and return a process exit code."""

    parser = _build_parser()
    args = parser.parse_args(argv)
    client: imaplib.IMAP4_SSL | None = None
    try:
        _validate_arguments(args)
        address = _read_account(args.address)
        auth_code = _read_auth_code()
        client = _connect(args, address, auth_code)
        folders = _select_requested_folders(list_folders(client), args.folder)
        previews = preview_folders(client, folders)
        _print_preview(previews)

        preview_failures = [item for item in previews if item.error]
        if preview_failures:
            raise MailCleanupError(
                "Deletion is blocked because one or more selected folders could not be previewed"
            )
        if not args.execute:
            print("Preview only. Re-run with --execute to request deletion.")
            return 0

        _confirm_execution(address, args.confirm_account)
        results = [
            delete_folder_messages(client, preview, args.batch_size)
            for preview in previews
        ]
        print("\nDeletion results:")
        for result in results:
            suffix = f"; ERROR: {result.error}" if result.error else ""
            print(
                f"  {result.folder.display_name}: snapshot={result.requested}, "
                f"deleted={result.deleted}, "
                f"snapshot_remaining={result.snapshot_remaining}, "
                f"folder_remaining={result.folder_remaining}{suffix}"
            )
        result_failures = [result for result in results if result.error]
        final_previews = preview_folders(client, folders)
        _print_preview(final_previews, "Final all-folder verification:")
        final_failures = [
            item
            for item in final_previews
            if item.error or (item.message_count is not None and item.message_count > 0)
        ]
        if result_failures or final_failures:
            print(
                "Deletion finished with "
                f"{len(result_failures)} operation error(s) and "
                f"{len(final_failures)} final verification issue(s).",
                file=sys.stderr,
            )
            return 1
        print("Deletion and post-delete verification completed successfully.")
        return 0
    except (imaplib.IMAP4.error, MailCleanupError, OSError, ssl.SSLError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1
    finally:
        if client is not None:
            try:
                client.logout()
            except (imaplib.IMAP4.error, OSError):
                pass


if __name__ == "__main__":
    raise SystemExit(run())

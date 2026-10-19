from __future__ import annotations

import unittest

from qq_mail_cleanup import (
    FolderPreview,
    MailCleanupError,
    MailFolder,
    _confirm_execution,
    _select_requested_folders,
    decode_modified_utf7,
    delete_folder_messages,
    list_folders,
    parse_list_item,
    preview_folder,
)


class FakeImapClient:
    def __init__(
        self,
        messages: dict[str, list[str]],
        uid_validity: str = "101",
    ) -> None:
        self.messages = {name: list(uids) for name, uids in messages.items()}
        self.capability_names = ("IMAP4REV1", "UIDPLUS")
        self.uid_validity = uid_validity
        self.selected: str | None = None
        self.deleted: set[str] = set()
        self.store_calls: list[str] = []
        self.rollback_calls: list[str] = []
        self.add_store_count = 0
        self.fail_add_store_at: int | None = None
        self.raise_add_store_at: int | None = None
        self.fail_expunge = False
        self.expunge_calls = 0

    def list(self):
        return "OK", [
            f'(\\HasNoChildren) "/" {name}'.encode("ascii")
            for name in self.messages
        ]

    def capability(self):
        return "OK", [" ".join(self.capability_names).encode("ascii")]

    def select(self, mailbox: str, readonly: bool = False):
        if mailbox not in self.messages:
            return "NO", [b"missing"]
        self.selected = mailbox
        return "OK", [str(len(self.messages[mailbox])).encode("ascii")]

    def response(self, code: str):
        if code != "UIDVALIDITY" or self.selected is None:
            return None, [None]
        return "UIDVALIDITY", [self.uid_validity.encode("ascii")]

    def uid(self, command: str, *args):
        assert self.selected is not None
        if command == "SEARCH":
            criterion = args[-1]
            uids = self.messages[self.selected]
            if criterion == "DELETED":
                uids = [uid for uid in uids if uid in self.deleted]
            return "OK", [" ".join(uids).encode("ascii")]
        if command == "STORE":
            uid_set, operation, _flags = args
            uids = uid_set.split(",")
            if operation == "+FLAGS.SILENT":
                self.add_store_count += 1
                self.store_calls.append(uid_set)
                if self.raise_add_store_at == self.add_store_count:
                    self.deleted.add(uids[0])
                    raise OSError("simulated STORE connection error")
                if self.fail_add_store_at == self.add_store_count:
                    self.deleted.add(uids[0])
                    return "NO", [b"simulated partial STORE failure"]
                self.deleted.update(uids)
                return "OK", [None]
            if operation == "-FLAGS.SILENT":
                self.rollback_calls.append(uid_set)
                self.deleted.difference_update(uids)
                return "OK", [None]
            raise AssertionError(f"Unexpected STORE operation: {operation}")
        if command == "EXPUNGE":
            uid_set = args[0]
            self.expunge_calls += 1
            if self.fail_expunge:
                return "NO", [b"simulated UID EXPUNGE failure"]
            targets = set(uid_set.split(","))
            expunged = targets & self.deleted
            self.messages[self.selected] = [
                uid for uid in self.messages[self.selected] if uid not in expunged
            ]
            self.deleted.difference_update(expunged)
            return "OK", [b"1"]
        raise AssertionError(f"Unexpected UID command: {command}")

    def unselect(self):
        self.selected = None
        return "OK", [b"UNSELECT completed"]


class MailboxParsingTests(unittest.TestCase):
    def test_decodes_literal_ampersand(self) -> None:
        self.assertEqual(decode_modified_utf7("A&-B"), "A&B")

    def test_parses_modified_utf7_folder(self) -> None:
        folder = parse_list_item(b'(\\HasNoChildren \\Sent) "/" "&XfJT0ZAB-"')

        self.assertEqual(folder.display_name, "\u5df2\u53d1\u9001")
        self.assertEqual(folder.wire_name, '"&XfJT0ZAB-"')
        self.assertTrue(folder.selectable)

    def test_recognizes_noselect_case_insensitively(self) -> None:
        folder = parse_list_item(b'(\\NoSelect) "/" "Archive"')

        self.assertFalse(folder.selectable)

    def test_parses_literal_mailbox_name(self) -> None:
        folder = parse_list_item((b'(\\HasNoChildren) "/" {7}', b'My Mail'))

        self.assertEqual(folder.wire_name, '"My Mail"')
        self.assertEqual(folder.display_name, "My Mail")

    def test_lists_folders_with_default_imap_arguments(self) -> None:
        client = FakeImapClient({'"INBOX"': []})

        folders = list_folders(client)

        self.assertEqual([folder.display_name for folder in folders], ["INBOX"])

    def test_rejects_an_empty_selectable_target(self) -> None:
        folders = [MailFolder('"All"', "All", frozenset({"\\noselect"}))]

        with self.assertRaises(MailCleanupError):
            _select_requested_folders(folders, [])


class DeleteFolderTests(unittest.TestCase):
    def test_deletes_stable_uid_snapshot_in_batches(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7", "11", "19", "25"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)

        result = delete_folder_messages(client, snapshot, batch_size=2)

        self.assertEqual(result.requested, 5)
        self.assertEqual(result.deleted, 5)
        self.assertEqual(result.snapshot_remaining, 0)
        self.assertEqual(result.folder_remaining, 0)
        self.assertIsNone(result.error)
        self.assertEqual(client.store_calls, ["4,7", "11,19", "25"])

    def test_does_not_delete_mail_arriving_after_preview(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.messages['"INBOX"'].append("99")

        result = delete_folder_messages(client, snapshot, batch_size=2)

        self.assertEqual(client.messages['"INBOX"'], ["99"])
        self.assertEqual(result.requested, 2)
        self.assertEqual(result.snapshot_remaining, 0)
        self.assertEqual(result.folder_remaining, 1)
        self.assertIn("arrived after preview", result.error or "")

    def test_uid_expunge_preserves_new_deleted_mail_outside_snapshot(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.messages['"INBOX"'].append("99")
        client.deleted.add("99")

        result = delete_folder_messages(client, snapshot, batch_size=2)

        self.assertEqual(client.messages['"INBOX"'], ["99"])
        self.assertEqual(client.deleted, {"99"})
        self.assertEqual(result.deleted, 2)
        self.assertEqual(result.folder_remaining, 1)

    def test_commits_only_partially_flagged_snapshot_after_store_failure(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7", "11", "19"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.fail_add_store_at = 2

        result = delete_folder_messages(client, snapshot, batch_size=2)

        self.assertEqual(client.messages['"INBOX"'], ["19"])
        self.assertEqual(client.deleted, set())
        self.assertEqual(result.deleted, 3)
        self.assertEqual(result.snapshot_remaining, 1)
        self.assertIn("STORE failed", result.error or "")
        self.assertEqual(client.expunge_calls, 2)

    def test_rolls_back_flags_after_expunge_failure(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.fail_expunge = True

        result = delete_folder_messages(client, snapshot)

        self.assertEqual(client.messages['"INBOX"'], ["4", "7"])
        self.assertEqual(client.deleted, set())
        self.assertEqual(result.deleted, 0)
        self.assertIn("UID EXPUNGE failed", result.error or "")

    def test_precisely_expunge_partial_flags_after_store_exception(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7", "11", "19"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.raise_add_store_at = 1

        result = delete_folder_messages(client, snapshot, batch_size=2)

        self.assertEqual(client.messages['"INBOX"'], ["7", "11", "19"])
        self.assertEqual(client.deleted, set())
        self.assertEqual(result.deleted, 1)
        self.assertIn("STORE raised", result.error or "")

    def test_blocks_changed_uid_validity(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7"]})
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)
        client.uid_validity = "202"

        result = delete_folder_messages(client, snapshot)

        self.assertEqual(client.store_calls, [])
        self.assertEqual(client.messages['"INBOX"'], ["4", "7"])
        self.assertIn("UIDVALIDITY changed", result.error or "")

    def test_blocks_server_without_uidplus(self) -> None:
        client = FakeImapClient({'"INBOX"': ["4", "7"]})
        client.capability_names = ("IMAP4REV1",)
        folder = MailFolder('"INBOX"', "INBOX", frozenset())
        snapshot = preview_folder(client, folder)

        result = delete_folder_messages(client, snapshot)

        self.assertEqual(client.store_calls, [])
        self.assertEqual(result.deleted, 0)
        self.assertIn("UIDPLUS", result.error or "")

    def test_skips_virtual_folder(self) -> None:
        client = FakeImapClient({})
        folder = MailFolder('"All"', "All", frozenset({"\\noselect"}))
        snapshot = FolderPreview(folder=folder, message_count=None)

        result = delete_folder_messages(client, snapshot)

        self.assertEqual(result.deleted, 0)
        self.assertIn("Noselect", result.error or "")


class ConfirmationTests(unittest.TestCase):
    def test_accepts_only_matching_account_confirmation(self) -> None:
        _confirm_execution("user@qq.com", "USER@qq.com")

        with self.assertRaises(MailCleanupError):
            _confirm_execution("user@qq.com", "other@qq.com")


if __name__ == "__main__":
    unittest.main()

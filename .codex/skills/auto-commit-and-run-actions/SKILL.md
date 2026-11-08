---
name: auto-commit-and-run-actions
description: Use after a code-changing task has been implemented and verified in a Git repository, when the user expects the completed changes to be committed and the relevant GitHub Actions workflow to run. Do not use for read-only analysis, failed verification, unresolved conflicts, or when the user explicitly says not to commit or push.
---

# Auto Commit And Run Actions

Complete the delivery loop after a coding task: verify, commit only the task-related changes, merge and push them according to repository policy, run the relevant GitHub Actions workflow once, and report its result.

## Preconditions

- Only start after the requested implementation is complete.
- Treat the user's invocation or request for automatic delivery as authorization to commit and push, but never expand that authorization to unrelated files.
- Read the nearest `AGENTS.md`, branch policy, contribution rules, and workflow definitions before changing Git state.
- If there are no code changes, do not create an empty commit; report that there is nothing to deliver.
- If verification fails, stop before committing and fix the failure. Do not commit a broken or partially verified state.
- Stop on authentication failure, unresolved merge conflicts, protected-branch rejection, or missing workflow permissions. Do not force-push or rewrite history.

## 1. Inspect And Verify

1. Record the repository root, current branch, upstream branch, remotes, and working-tree status.
2. Separate task-related changes from pre-existing or unrelated changes. If unrelated changes exist, leave them untouched and stage only the files created or modified for the task.
3. Review the final diff and run `git diff --check` to catch whitespace errors.
4. Run the narrowest meaningful build, tests, lint, or validation required by the repository and the changed files.
5. Scan the staged diff for secrets, tokens, passwords, credentials, generated artifacts, databases, logs, and temporary files.

## 2. Commit And Merge

1. Follow the repository's branch policy. For this repository, implement and commit directly on `master` by default unless the user specifies another branch.
2. Synchronize with the remote before committing when doing so cannot overwrite local task changes.
3. Stage explicit task paths. Avoid `git add -A` unless the repository is clean and every change belongs to the task.
4. Create one coherent commit with a conventional message such as `fix:`, `feat:`, `refactor:`, or `ci:`.
5. If the work is on another branch, merge it into `master` using a fast-forward merge when possible. Work committed directly on `master` needs no merge.
6. Push the delivery branch and any source branch required by repository policy. Never use force push.

## 3. Run GitHub Actions Once

1. Inspect `.github/workflows/*.{yml,yaml}` and choose the workflow that covers the changed paths and delivery branch.
2. Prefer the workflow run already triggered by the push. Treat that as the required single run; do not trigger a duplicate manual run.
3. If the workflow has no push trigger but supports `workflow_dispatch`, trigger it once with the correct ref. Use `gh workflow run <workflow-file> --ref <branch>` when `gh` is authenticated.
4. If `gh` is unavailable, use an available authenticated GitHub integration. Never place a token in a command line, source file, workflow file, or log.
5. Locate the run by workflow, branch, event, and exact commit SHA. Ensure it corresponds to the commit just pushed.
6. Wait for completion with `gh run watch <run-id> --exit-status` or the equivalent API polling. Use a bounded wait appropriate to the workflow; stop waiting and report the run URL if it exceeds the expected duration.
7. Trigger the workflow at most once. Do not retry failed runs automatically unless the user explicitly requests a retry.

## 4. Report

Return a concise delivery summary containing:

- Commit SHA and message.
- Branches committed, merged, and pushed.
- Verification commands and outcomes.
- Workflow name, run URL, conclusion, and any failed job or step.
- Any remaining blocker that prevented commit or workflow execution.

Do not claim success until the workflow run for the pushed commit has completed successfully.

## Safety Rules

- Never commit credentials or sensitive data.
- Never include unrelated user changes.
- Never bypass repository branch protection, force-push, amend pushed commits, or delete remote branches.
- Never claim tests or Actions passed without checking their actual results.
- If a required step cannot be completed, stop cleanly and report the exact blocker instead of fabricating completion.

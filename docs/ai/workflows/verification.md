# Verification workflow

**Use when:** Completing an implementation, bug fix, refactor, or documentation change and selecting what to check before reporting.

## 1. Map changes to risks

Inspect the final diff and identify affected Modules, layers, external contracts, persistence, and side effects. Read `09-testing.mdc` and choose its change-to-check row for each material change. Do not run every test project by default.

## 2. Run focused checks first

Start with the smallest relevant test or build target. Add architecture, contract, integration, SQL Server, or fake-provider checks only when the changed behavior or boundary requires them. If a check fails, determine whether the failure is caused by the change before expanding scope.

For documentation-only changes, check links, scope statements, duplicated guidance, and consistency with the owning Rules; application tests are not required. For code behavior changes, use focused tests from the affected Module. Expand to solution-wide checks only when the scope or observed failures justify it.

## 3. Review artifacts and boundaries

Before reporting, inspect `git diff` and status. Confirm no unrelated user changes were overwritten, no generated or secret-bearing files were added accidentally, names and file placement follow applicable Rules, and cross-Module references respect PublicApi/Integration Event boundaries. For migrations, follow `database-migration.md`; for outbound effects, verify idempotency/retry assumptions rather than inferring them from a passing unit test.

## 4. Report exactly what was checked

State commands or test projects actually run, their pass/fail result, and any checks intentionally not run. Do not imply that untested Stage/production/provider behavior is confirmed. Separate local evidence from external-environment evidence and list remaining blockers.

Commit, push, merge, deploy, or contact an external party only when authorized for that action and task.

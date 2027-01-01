# Verification workflow

**Use when:** Completing an implementation, bug fix, refactor, or documentation change and selecting what to check before reporting.

## 1. Map changes to risks

Inspect the final diff and identify affected Modules, layers, external contracts, persistence, and side effects. Read `09-testing.mdc` and choose its change-to-check row for each material change. Do not run every test project by default.

## 2. Run focused checks first

Start with the smallest relevant test or build target. Add architecture, contract, integration, SQL Server, or fake-provider checks only when the changed behavior or boundary requires them. If a check fails, determine whether the failure is caused by the change before expanding scope.

For documentation-only changes, check links, scope statements, duplicated guidance, and consistency with the owning Rules; application tests are not required. For code behavior changes, use focused tests from the affected Module. Expand to solution-wide checks only when the scope or observed failures justify it.

For a small code change, build the affected projects and run the affected tests. Add focused real SQL tests for persistence changes, SQL and RabbitMQ tests for broker/messaging changes, Architecture and Analyzer tests for architectural changes, and Contract tests for public compatibility changes. At final module acceptance, run the complete affected module suite when the task authorizes it. Honor explicit restrictions. Avoid repeated successful runs, full Integration suites for routine edits and stress tests or benchmarks unless required. Read the relevant source and evidence only.

## 3. Review artifacts and boundaries

Before reporting, inspect `git diff` and status. Confirm no unrelated user changes were overwritten, no generated or secret-bearing files were added accidentally, names and file placement follow applicable Rules, and cross-Module references respect PublicApi/Integration Event boundaries. For migrations, follow `database-migration.md`; for outbound effects, verify idempotency/retry assumptions rather than inferring them from a passing unit test.

## 4. Report exactly what was checked

State commands or test projects actually run, their pass/fail result, and any checks intentionally not run. Do not imply that untested Development/Stage/provider behavior is confirmed. The current shared environments are Development and Stage; local isolated verification is not deployment acceptance. For an authorized environment acceptance, verify revision, reviewed migration history, connection destinations and principals, host readiness, expected queues, representative smoke tests and logs. Never deploy or run destructive fixture tests on shared environments without explicit authorization. Separate local evidence from external-environment evidence and list remaining blockers.

Report changed files, tests added or modified, checks actually executed, PASS/FAIL/SKIP counts, build errors and warnings, unexecuted tests, coverage gaps, blockers, and cleanup evidence for any dedicated resources. Keep inventory separate from execution totals and distinguish observed behavior from measured line or branch coverage.

For infrastructure-wide changes, verify affected module registrations, architecture/analyzer gates and applicable real-provider tests. Compare exact existing failures/skip identities with the baseline; report known business diagnostics separately and do not alter their assertions or business rules without authorization. Commit, push, merge, deploy, or contact an external party only when authorized for that action and task.

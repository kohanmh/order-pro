# Azure DevOps PBI delivery workflow

**Use when:** The task explicitly asks to implement or deliver one or more Azure DevOps PBIs. This workflow does not assume that both backend and frontend repositories are in scope.

## 1. Read the work item and define scope

Read the PBI description, acceptance criteria, links, tags, current state, and relevant board/project policies. Identify which repositories and areas are actually needed. Do not infer fixed Sprint, Area Path, task prefixes, estimates, or tags from an older work item; use the current PBI and board conventions.

Break work into backend and frontend tasks only when both sides need changes. Keep each task small enough for the team's current estimation policy. Do not create or update Azure DevOps work items unless work-item management is explicitly included in the user's request.

## 2. Prepare only the repositories in scope

Work only in repositories required by the acceptance criteria. Follow the branch/base requested by the user and the repository's current contribution process. Do not automatically create a Frontend branch or pull unrelated repositories into a backend-only PBI.

If the user explicitly includes branch creation, use the requested branch name/base. Preserve pre-existing working-tree changes and never overwrite unrelated user work.

## 3. Implement by repository

For backend work, read the root `AGENTS.md`, the relevant `docs/ai/rules/` files, and the matching skills/workflows. Commands follow [add-command-use-case](../skills/add-command-use-case/SKILL.md); reads follow [add-query-use-case](../skills/add-query-use-case/SKILL.md); Domain changes follow [domain-modeling](../skills/domain-modeling/SKILL.md).

For frontend work, read that repository's own entry instructions and localization/component conventions. Keep frontend-only requirements out of the backend's general engineering Rules.

Keep the implementation focused on the PBI acceptance criteria. Record progress in Azure DevOps only when explicitly authorized as part of the task.

## 4. Verify and report

Choose checks using the touched repository's change-to-check guidance. Run focused checks first, then broaden when failures or the PBI's risk require it. Report acceptance criteria covered, repositories changed, checks run, and any remaining work.

Commit, push, merge, or deploy only when authorized by the user. Authorization already given for the current task remains valid for that task; do not assume it applies to later unrelated tasks.

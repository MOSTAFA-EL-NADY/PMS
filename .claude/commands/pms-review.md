---
description: Review the current branch with three agents (code, security, tests) and merge their findings.
argument-hint: "[base branch, default master]"
---

Base branch: `$ARGUMENTS` (use `master` if that is empty).

Review the changes on this branch against the base branch.

1. Run `git fetch origin` if possible, then get the diff with
   `git diff <base>...HEAD` and the list of changed files. If the diff is empty,
   say so and stop.
2. Start these three subagents **in parallel**, giving each the base branch and the list of
   changed files:
   - `pms-code-reviewer`
   - `pms-security-reviewer`
   - `pms-test-writer` (proposal only, step 1 – it must not write files yet)
3. Merge their results into one report:
   - One table of findings sorted by severity (security critical/high and code blockers first),
     with the agent that found each one. Drop duplicates.
   - The test writer's proposed tests as a short list.
   - A one-line verdict: ready to open a PR, or what must be fixed first.
4. Ask the user whether to (a) fix any findings, (b) let `pms-test-writer` write the proposed
   tests, or both. Follow the Working Agreement in `CLAUDE.md`: change nothing until they say yes.

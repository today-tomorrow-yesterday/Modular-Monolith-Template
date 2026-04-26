---
description: End the session — summarize completed work, write handoff file, capture learnings
allowed-tools: Bash, Read, Write
---

Load the `session-management` skill and execute the **session end protocol** now.

Steps:
1. Summarize what was completed this session (with specific file paths)
2. Run `git status` to check for uncommitted changes
3. List what is still pending (actionable, with enough context to resume cold)
4. Identify any non-obvious discoveries worth capturing in "Learned"
5. Write the handoff file to `.claude/handoff.md` using the standard format
6. If any learnings apply beyond this project, note them for auto-memory

Git state:
!`git status --short`
!`git log --oneline -5`

Write the handoff now. Do not ask for confirmation — write it.

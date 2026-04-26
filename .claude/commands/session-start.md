---
description: Start a session — load handoff context and summarize where we left off
allowed-tools: Read, Bash
---

Load the `session-management` skill and execute the **session start protocol** now.

Steps:
1. Read `.claude/handoff.md` if it exists
2. Read `C:\Users\trerh\.claude-udig\projects\X--SES-223-MM-template\memory\MEMORY.md` for project rules
3. Summarize the current state in 3 lines:
   - "Last completed: [task]"
   - "Pending: [items]"
   - "Ready to: [suggested next step]"

Current branch:
!`git branch --show-current`
!`git log --oneline -3`

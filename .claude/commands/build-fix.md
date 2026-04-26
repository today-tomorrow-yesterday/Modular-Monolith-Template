---
description: Start a bounded build-fix loop — iteratively fixes compilation errors up to 5 iterations
allowed-tools: Bash, Read, Edit, Grep, Glob
---

Load the `autonomous-loops` skill and start a **build-fix loop** now.

Rules:
- Hard cap: 5 iterations
- After each iteration report: errors before → errors fixed → errors remaining
- If error count does not decrease between iterations → declare STUCK and stop
- If error count increases → declare REGRESSION, revert the last change, and stop
- Never delete code to make errors disappear — fix the root cause

Start:
1. Run `dotnet build --no-incremental 2>&1`
2. Count and categorize errors
3. Fix highest-impact errors first (those that cascade)
4. Report iteration status
5. Repeat until 0 errors or exit condition

Current build state:
!`dotnet build --no-incremental 2>&1 | tail -30`

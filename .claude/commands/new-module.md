---
description: Scaffold a complete new module — Domain, Application, Infrastructure, Presentation, IntegrationEvents, and tests
argument-hint: <ModuleName>
allowed-tools: Bash, Read, Write, Edit, Glob, Grep
---

Load the `new-module` skill and scaffold a complete new module named **$ARGUMENTS**.

If no module name was provided, ask for it before proceeding.

Follow the new-module skill exactly — create the full directory structure, all project files, and register the module in the solution and API host. Reference the SampleOrders module as the canonical example for every pattern.

After scaffolding:
1. Run `dotnet build` to verify the new module compiles
2. Run the `verify` workflow to confirm no convention violations
3. List all created files

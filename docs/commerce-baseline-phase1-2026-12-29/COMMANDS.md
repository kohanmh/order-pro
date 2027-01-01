# Phase 1 commands

From `OrderPro.Service`. The repo SDK is not on the default PATH of this machine; set `DOTNET_ROOT` first. Do not set Stage/Production connection strings.

The test executable is the xUnit v3 in-process runner. Filter with `-class`, not `--filter-class`.

```powershell
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$env:PATH = "$env:USERPROFILE\.dotnet;$env:PATH"
$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"

# Characterization (must stay green; skipped SQL cases are reported separately)
& $dotnet build src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/OrderPro.Modules.Catalog.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Catalog.UnitTests.exe -class "*CommerceBaselineAllowed*"

& $dotnet build src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/OrderPro.Modules.Ordering.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Ordering.UnitTests.exe -class "*CommerceBaselineAllowed*"
& src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Ordering.UnitTests.exe -class "*CommerceBaselineMeasurement*" -showLiveOutput

& $dotnet build src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/OrderPro.Modules.Pricing.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Pricing.UnitTests.exe -class "*CommerceBaselineAllowed*"

& $dotnet build src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/OrderPro.Modules.Engagement.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Engagement/tests/OrderPro.Modules.Engagement.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Engagement.UnitTests.exe -class "*CommerceBaseline*" -showLiveOutput

& $dotnet build src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/OrderPro.Modules.Inventory.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Inventory.UnitTests.exe -class "*CommerceBaselineAllowed*"

& $dotnet build src/Modules/Customers/tests/OrderPro.Modules.Customers.UnitTests/OrderPro.Modules.Customers.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Customers/tests/OrderPro.Modules.Customers.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Customers.UnitTests.exe -class "*CommerceBaselineAllowed*"

& $dotnet build src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/OrderPro.Modules.Assistant.UnitTests.csproj -p:NuGetAudit=false
& src/Modules/Assistant/tests/OrderPro.Modules.Assistant.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Assistant.UnitTests.exe -class "*CommerceBaselineAllowed*"

# Desired-rule diagnostics (failures are the gap report)
& src/Modules/Ordering/tests/OrderPro.Modules.Ordering.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Ordering.UnitTests.exe -class "*CommerceBaselineDesiredRuleGap*"
& src/Modules/Catalog/tests/OrderPro.Modules.Catalog.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Catalog.UnitTests.exe -class "*CommerceBaselineDesiredRuleGap*"
& src/Modules/Inventory/tests/OrderPro.Modules.Inventory.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Inventory.UnitTests.exe -class "*CommerceBaselineDesiredRuleGap*"
& src/Modules/Pricing/tests/OrderPro.Modules.Pricing.UnitTests/bin/Debug/net10.0/OrderPro.Modules.Pricing.UnitTests.exe -class "*CommerceBaselineDesiredRuleGap*"
```

Frontend, from `Frontend`. Repo contract is `pnpm@10.15.0`. Official scripts are `pnpm test`, `pnpm typecheck`, and `pnpm lint`. The customer-only contract subset is:

```powershell
node ./tests/run-contract-tests.mjs --apps=customer
```

SQL integration tests stay skipped unless a disposable local SQL Server is explicitly configured. Simulation timings in measurement tests are not SQL timings.

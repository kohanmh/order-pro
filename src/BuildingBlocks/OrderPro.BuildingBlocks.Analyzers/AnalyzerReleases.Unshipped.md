### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
OPP001 | Persistence | Error | Direct EF save
OPP002 | Persistence | Error | Unauthorized context
OPP003 | Persistence | Error | Direct Dapper access
OPP004 | Persistence | Error | Unauthorized database connection
OPP005 | Persistence | Error | Write credential in query path
OPP006 | Persistence | Error | Direct EF bulk write or raw SQL
OPP007 | Persistence | Error | Unauthorized transaction
OPP008 | Persistence | Error | Persistence abstraction leaks
OPP009 | Persistence | Error | Explicit typed query consistency policy
OPP010 | Persistence | Error | Owning module idempotency contract
OPP011 | Persistence | Error | Cross-module implementation dependency
OPP012 | Persistence | Error | Legacy messaging setup
OPP013 | Persistence | Error | Opt-in idempotency executor boundary (assembly ownership, exact definition owners, raw lifecycle, DI and storage enforcement)
OPP014 | Persistence | Error | Shared technical key policy (bounded semantic key provenance)
OPP015 | Persistence | Error | Shared FluentValidation key extension
OPP016 | Persistence | Error | Correct shared physical capacity for technical EF property
OPP017 | Persistence | Error | Shared technical fingerprint formatting and matching

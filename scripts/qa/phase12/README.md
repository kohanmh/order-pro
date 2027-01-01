# Phase 12 local load gate

Default invocation sends no traffic.

```powershell
powershell -File .\scripts\qa\phase12\local-load-gate.ps1
```

A local run requires all of the following:

- `-Target http://127.0.0.1:<port>` or `http://localhost:<port>`
- `-Scenario catalog`, `group-price`, `checkout`, or `retry`
- `-Vus 1`, then `5`, then `10`
- `$env:ORDERPRO_PHASE12_LOCAL_LOAD = '1'`
- k6 installed
- local API using test doubles for SMS, payment, notification, and queue

Stage hosts are refused. Mixed scenarios are refused. Checkout and retry also require `$env:ORDERPRO_PHASE12_ALLOW_TEST_CHECKOUT = '1'` and a non-online payment method.

Percentiles must be computed from raw samples:

```powershell
powershell -File .\scripts\qa\phase12\percentiles-from-raw.ps1 -SamplePath .\raw-ms.txt
```

p99 is omitted when the sample count is below 100.

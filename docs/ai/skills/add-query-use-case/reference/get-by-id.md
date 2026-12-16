# Get one resource by ID

Use this shape for a read-only detail Query. The Query does not require an HTTP endpoint; add one only when requested. Follow `11-application-slice-files.mdc` and keep each type in a separate file.

## Application files

```text
Application/<Concept>/Queries/Get<X>/Get<X>Query.cs
Application/<Concept>/Queries/Get<X>/Get<X>QueryHandler.cs
Application/<Concept>/Queries/Get<X>/<X>Response.cs
```

Use `Get<X>Query` as a public sealed record implementing `IQuery<XResponse>`, an internal handler, and a public response record shaped for this use case. Keep names, file names, folders, and namespace aligned.

## Handler

- Read with Dapper through `IDbConnectionFactory`; pass the `CancellationToken` to connection creation and Dapper using `CommandDefinition`.
- Query only the owning Module's schema. Project the fields the detail caller needs; do not use `SELECT *` or return an Entity.
- If no row exists, return the established not-found `Result`/`Error` for this resource. Expected failures are Result values, not exceptions.
- Include a concurrency token in the response only when a subsequent write contract needs it; do not copy it just because another detail response has one.
- For a related entity in the same Module, join only within this schema. For data owned by another co-hosted Module, call its PublicApi and compose the result in Application. Use HTTP only across an actual network/deployment boundary. Never join another Module's tables.

## HTTP entry (only when requested)

Add `Presentation/<Concept>/Get<X>.cs` as a separate `IEndpoint` file. Map the route identifier to the Query, send it through `ISender` with cancellation, and map `Result<XResponse>` according to `06-api.mdc` (`Results.Ok(value)` on success and `ApiResults.Problem` on failure). Swagger documents `XResponse`, not `Result<XResponse>`.

If the detail operation has authorization or resource-scope requirements, enforce them as described by `06-api.mdc`; a client-supplied ID is not proof of ownership.

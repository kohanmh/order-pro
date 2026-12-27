# Integration Event workflow

**Use when:** A Module publishes or consumes an asynchronous fact across a Module boundary, or its Outbox/Inbox delivery changes.

## 1. Choose the correct communication path

Confirm the business need and deployment boundary. Use PublicApi for an immediate synchronous call between co-hosted Modules, an Integration Event for a committed fact another Module handles asynchronously, and HTTP only across a real network/deployment boundary. Do not publish an event just to obtain a synchronous response.

Read `02-modules.mdc`, `04-application.mdc`, `05-infrastructure.mdc`, and `08-integration-events.mdc`. Read `03-domain.mdc` if the change raises a Domain Event and `09-testing.mdc` for verification.

## 2. Define publisher contract and identity

The publisher owns the Integration Event contract in its `IntegrationEvents` project. Include only stable identifiers and the minimum data consumers need; do not expose Entities or persistence types. Preserve additive compatibility where possible and plan breaking changes deliberately.

Define what each key identifies and keep them distinct:

- Event ID: one logical fact, unchanged across redelivery or republish.
- Inbox receipt `(EventId, HandlerIdentity)`: one handler's processing of that event.
- Business operation key: one business operation, even if separate events refer to it.
- Provider idempotency key: one external-provider request, reused across attempts only when provider-supported.

Use the same event ID and UTC occurrence time for retries of the same fact. Do not create a new event identity for every transport attempt.

## 3. Implement the Outbox publisher path

Raise a Domain Event inside the owning Aggregate after the state change succeeds. Persist the aggregate change and Outbox record atomically using the existing Module infrastructure. In an Application Domain Event handler, map that fact to the publisher-owned Integration Event and use the approved module publisher in [Integration Events](../rules/08-integration-events.mdc); do not publish from an Entity, `SaveChanges` interceptor, or directly through MassTransit's `IBus`.

## 4. Implement the Inbox consumer path

Register the consumer using the host's existing bus and the consuming Module's established consumer assembly. The consumer records/claims the event through the existing Inbox path and dispatches a local Application Command. Make the handler's local transition idempotent. Persist business state and receipt atomically when they share the same database; when the handler crosses a PublicApi boundary, use a business operation key or equivalent idempotent state transition because the transactions cannot be joined.

Do not assume an existence check followed by processing is safe under concurrent workers. Use the existing atomic claim/unique-key/lease protocol; preserve stable handler identity across refactors.

## 5. Handle failures and external effects

Keep failed handling retryable under the established bounded retry/backoff/dead-letter policy. Do not mark a failed handler successful. Inbox/Outbox and leases provide at-least-once delivery, not exactly-once external effects.

For SMS, payment, webhook, or another side effect, retry only when the provider documents idempotency and the exact same key can be reused. Otherwise reconcile acceptance or retain an explicit indeterminate/manual-review state after an unknown outcome; never blindly resend after timeout or crash.

## 6. Verify

Select tests from `09-testing.mdc`: contract tests for event shape, SQL Server integration tests with competing workers and duplicate delivery for claims/idempotency, and fake-provider tests for external request keys and unknown outcomes. Do not claim exactly-once delivery from an Inbox receipt or a single local database row. Use controlled live-provider tests only when explicitly authorized.

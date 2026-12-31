# SMS provider selection

Identity requests OTP delivery through `INotificationApi.EnqueueOtpAsync` in process.
Only the contract lives in `OrderPro.Modules.Notification.PublicApi`; its implementation
is in Notification.Application and dispatches the existing `EnqueueOtpCommand` through
MediatR. Validation, idempotency and persistence still create a pending Delivery for the
normal background worker. Identity requires no Notification HTTP URL or internal API key
for this operation. Existing HTTP notification endpoints remain for other callers.

In admin Settings, open the login/SMS group, choose `SMS_PROVIDER`, select Fava (`fava`)
or Ghasedak (`ghasedak`), and save. The existing Identity runtime-setting API persists
the override and invalidates the settings cache. Reset restores the environment default.

Identity stores `SMS_PROVIDER` as generic text. It does not list, validate or configure
SMS vendors, and its OTP code only requests delivery. Notification owns provider identifiers,
credentials, defaults, supported-provider validation and dispatch. Its composition root exposes
the configured default through the existing generic runtime-settings configuration mechanism.

Notification reads the selection through the existing
`IIdentityRuntimeSettingsApi.GetStringRuntimeSettingAsync("SMS_PROVIDER", defaultProvider)` method before
each delivery dispatch. No additional HTTP endpoint or OTP operation is introduced.
Queued deliveries use the setting
effective when they are dispatched; an in-flight HTTP request keeps its original provider.
No application restart is required. The existing settings contract returns the configured
default when no effective runtime value is available. A provider failure never switches
to the other provider automatically.

`Notification:Sms:Provider` supplies the default when no runtime override exists.
Local-stage defaults to `fava`; other environments retain their existing defaults.
The selected provider's credentials must be configured on every worker that processes
that environment's shared deliveries table.

Fava credentials belong in User Secrets or environment variables:

- `Notification:Fava:ApiKey` / `Notification__Fava__ApiKey`
- `Notification:Fava:SendUrl` / `Notification__Fava__SendUrl`
- `Notification:Fava:SourceNumber` / `Notification__Fava__SourceNumber`
- Optional `Notification:Fava:OtpMessageTemplate`, containing `{code}`.

Ghasedak continues using `Notification:Sms:ApiKey`, `VerifyUrl`, `Template`, `SendUrl`
and `LineNumber`. Neither provider's key is exposed in the Settings screen.

Both SMS clients explicitly exclude HTTP resilience handlers inherited from global
module defaults, preventing transport-level POST hedging/retries. Fava OTP timeouts
and network failures are terminal for that delivery attempt because acceptance is unknown.
Ordinary SMS keeps the existing delivery retry policy for transient errors.

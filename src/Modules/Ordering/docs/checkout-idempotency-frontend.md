# Checkout idempotency (frontend)

`POST /v1/ordering/carts/{cartId}/checkout`

The idempotency key is stored only when the order transaction commits. It is scoped to the signed-in actor (`{actorUserId}:{trimmed key}`).

## Same-key retry

Retry the same `idempotencyKey` and the same body. Do not call Preview again only because the HTTP call timed out.

These fields must stay fixed for that key:

- `cartId` (path)
- `paymentMethodId`
- `deliveryMethodId`
- `vendorId`
- `vendorBranchId`
- `notes` after trim (`null`, `""`, and whitespace-only match each other)

`cartRowVersion` must be sent on every call. After the order is claimed it is not part of the fingerprint, so a stale preview version is still a valid retry. Visit, bearer, and order user are not in the fingerprint either.

## When the same key is safe

| What the client saw | Same key | What comes back |
| --- | --- | --- |
| 200 and `discountCommitPending: false` | Yes | Same `orderId`. The first body status is `در انتظار رزرو` (stock reserve is still async). A later replay is `ثبت شده`. Treat the order as placed. |
| 200 and `discountCommitPending: true` | Yes | Same `orderId`, pending again until the outbox commits the discount, then `ثبت شده`. Still one order. Show the pending copy and leave the cart. |
| Timeout, dropped connection, or 5xx after the request may have been saved | Yes, with the original body | The replay above, or a normal new checkout if nothing was saved. |
| `409 Ordering.IdempotencyConflict` | Only with the original fields restored | The first order stands. A different payment, delivery, vendor, branch, or notes value on that key is rejected. |
| `409 Ordering.ConcurrencyConflict`, empty cart, stale gift, or discount reserve failed, and no `orderId` was returned | No | Nothing was claimed, or the cart moved. Fresh Preview, then a new key. |

## `discountCommitPending`

`true` means the order row exists and the discount reservation is not confirmed committed (the commit failed, or the commit check itself failed). Quota stays on that one reservation. A same-key retry does not reserve again and does not commit again; the outbox finishes the commit. The next same-key call after that commit returns `ثبت شده` with `discountCommitPending: false`.

`false` on a 200 means the client can treat the order as placed. Do not use the status text alone: the first success is `در انتظار رزرو`, and a replay of a committed discount is `ثبت شده`.

After `IdempotencyConflict` or any response that already returned an `orderId`, do not Preview and then change payment, delivery, vendor, branch, or notes under the same key.

import http from "k6/http";
import { check } from "k6";
import { requireLocalTarget } from "./allowlist.js";

export const options = {
  vus: 1,
  iterations: 2,
  thresholds: {
    http_req_failed: ["rate<0.01"],
  },
};

export default function () {
  const base = requireLocalTarget();
  if (__ENV.ORDERPRO_PHASE12_ALLOW_TEST_CHECKOUT !== "1") {
    throw new Error("Retry load requires ORDERPRO_PHASE12_ALLOW_TEST_CHECKOUT=1.");
  }

  const token = __ENV.ORDERPRO_E2E_ACCESS_TOKEN;
  const cartId = __ENV.ORDERPRO_E2E_CART_ID;
  const key = __ENV.ORDERPRO_E2E_IDEMPOTENCY_KEY;
  const cartRowVersion = __ENV.ORDERPRO_E2E_CART_ROW_VERSION;
  if (!token || !cartId || !key || !cartRowVersion) {
    throw new Error("Retry load needs a local cart, row version, and one stable idempotency key.");
  }

  const response = http.post(
    `${base}/v1/ordering/carts/${cartId}/checkout`,
    JSON.stringify({
      idempotencyKey: key,
      cartRowVersion,
      paymentMethodId: __ENV.ORDERPRO_E2E_PAYMENT_METHOD_ID,
      deliveryMethodId: __ENV.ORDERPRO_E2E_DELIVERY_METHOD_ID,
    }),
    {
      headers: {
        Authorization: `Bearer ${token}`,
        clientId: "customer",
        "Content-Type": "application/json",
      },
      tags: { scenario: "retry" },
    },
  );
  check(response, {
    "retry response is recorded": (r) => r.status === 200 || r.status === 409,
  });
}

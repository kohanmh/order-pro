import http from "k6/http";
import { check } from "k6";
import { requireLocalTarget } from "./allowlist.js";

export const options = {
  vus: Number(__ENV.VUS || 1),
  duration: __ENV.DURATION || "15s",
  thresholds: {
    http_req_failed: ["rate<0.01"],
    http_req_duration: ["p(95)<1500"],
  },
};

export default function () {
  const base = requireLocalTarget();
  if (__ENV.ORDERPRO_PHASE12_ALLOW_TEST_CHECKOUT !== "1") {
    throw new Error("Checkout load requires ORDERPRO_PHASE12_ALLOW_TEST_CHECKOUT=1 and a non-online payment method.");
  }

  const token = __ENV.ORDERPRO_E2E_ACCESS_TOKEN;
  const cartId = __ENV.ORDERPRO_E2E_CART_ID;
  const paymentMethodId = __ENV.ORDERPRO_E2E_PAYMENT_METHOD_ID;
  const deliveryMethodId = __ENV.ORDERPRO_E2E_DELIVERY_METHOD_ID;
  if (!token || !cartId || !paymentMethodId || !deliveryMethodId) {
    throw new Error("Checkout load needs local cart, payment, and delivery test identifiers.");
  }

  const response = http.post(
    `${base}/v1/ordering/carts/${cartId}/checkout/preview`,
    JSON.stringify({
      paymentMethodId,
      deliveryMethodId,
    }),
    {
      headers: {
        Authorization: `Bearer ${token}`,
        clientId: "customer",
        "Content-Type": "application/json",
      },
      tags: { scenario: "checkout-preview" },
    },
  );
  check(response, {
    "preview status is 200": (r) => r.status === 200,
    "preview body is not an error envelope": (r) => r.status !== 200 || !(r.body || "").includes('"success":false'),
  });
}

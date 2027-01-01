import http from "k6/http";
import { check } from "k6";
import { requireLocalTarget } from "./allowlist.js";

export const options = {
  vus: Number(__ENV.VUS || 1),
  duration: __ENV.DURATION || "15s",
  thresholds: {
    http_req_failed: ["rate<0.01"],
    http_req_duration: ["p(95)<800"],
  },
};

export default function () {
  const base = requireLocalTarget();
  const token = __ENV.ORDERPRO_E2E_ACCESS_TOKEN;
  const customerId = __ENV.ORDERPRO_E2E_CUSTOMER_ID;
  const storeId = __ENV.ORDERPRO_E2E_STORE_ID;
  if (!token || !customerId || !storeId) {
    throw new Error("Group price load needs local test token, customer id, and store id.");
  }

  const response = http.post(
    `${base}/v1/pricing/product-offers/resolve`,
    JSON.stringify({
      customerId,
      storeId,
      lines: [{ productId: __ENV.ORDERPRO_E2E_PRODUCT_ID, quantity: 12 }],
    }),
    {
      headers: {
        Authorization: `Bearer ${token}`,
        clientId: "customer",
        "Content-Type": "application/json",
      },
      tags: { scenario: "group-price" },
    },
  );
  check(response, {
    "group price status is 200": (r) => r.status === 200,
    "group price body is not an error envelope": (r) => r.status !== 200 || !(r.body || "").includes('"success":false'),
  });
}

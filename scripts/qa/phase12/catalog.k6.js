import http from "k6/http";
import { check } from "k6";
import { requireLocalTarget } from "./allowlist.js";

export const options = {
  vus: Number(__ENV.VUS || 1),
  duration: __ENV.DURATION || "15s",
  thresholds: {
    http_req_failed: ["rate<0.01"],
    http_req_duration: ["p(95)<500"],
  },
};

export default function () {
  const base = requireLocalTarget();
  const token = __ENV.ORDERPRO_E2E_ACCESS_TOKEN;
  const customerId = __ENV.ORDERPRO_E2E_CUSTOMER_ID;
  const storeId = __ENV.ORDERPRO_E2E_STORE_ID;
  if (!token || !customerId || !storeId) {
    throw new Error("Catalog load needs a local test token, customer id, and store id.");
  }
  const response = http.get(
    `${base}/v1/catalog/products?page=1&pageSize=20&customerId=${customerId}&storeId=${storeId}`,
    {
      headers: { Authorization: `Bearer ${token}`, clientId: "customer" },
      tags: { scenario: "catalog" },
    },
  );
  check(response, {
    "catalog status is 200": (r) => r.status === 200,
    "catalog body is not an error envelope": (r) => r.status !== 200 || !(r.body || "").includes('"success":false'),
  });
}

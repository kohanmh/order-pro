import http from "k6/http";
import { check } from "k6";

export const options = {
  vus: Number(__ENV.VUS || 5),
  duration: __ENV.DURATION || "30s",
  thresholds: {
    http_req_failed: ["rate<0.02"],
    http_req_duration: ["p(95)<3000"],
  },
};

export default function () {
  const base = (__ENV.ORDERPRO_API_BASE_URL || "http://localhost:5000").replace(/\/$/, "");
  const token = __ENV.ORDERPRO_E2E_ACCESS_TOKEN;
  const customerId = __ENV.ORDERPRO_E2E_CUSTOMER_ID;
  const storeId = __ENV.ORDERPRO_E2E_STORE_ID;
  const conversationId = __ENV.ORDERPRO_E2E_CONVERSATION_ID;
  const response = http.post(
    `${base}/v1/assistant/messages`,
    JSON.stringify({
      customerId,
      storeId,
      conversationId,
      text: "قیمت و موجودی محصول را خلاصه کن",
      idempotencyKey: `qa-k6-assistant-${__VU}-${__ITER}-${Date.now()}`,
    }),
    {
      headers: {
        Authorization: `Bearer ${token}`,
        clientId: "customer",
        "Content-Type": "application/json",
      },
    },
  );
  if (__VU === 1 && __ITER === 0 && response.status !== 200) {
    console.error(`assistant load diagnostic: HTTP ${response.status}, error=${response.error || "none"}`);
  }
  check(response, {
    "assistant response is successful": (r) => r.status === 200,
    "assistant response is JSON": (r) =>
      (r.headers["Content-Type"] || "").includes("application/json"),
  });
}

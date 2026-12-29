export function requireLocalTarget() {
  const raw = (__ENV.ORDERPRO_LOAD_TARGET || "").replace(/\/$/, "");
  if (!raw) {
    throw new Error("ORDERPRO_LOAD_TARGET is required. The script sends no traffic by default.");
  }

  let url;
  try {
    url = new URL(raw);
  } catch {
    throw new Error("ORDERPRO_LOAD_TARGET is not a valid URL.");
  }

  const local = url.protocol === "http:" && (url.hostname === "localhost" || url.hostname === "127.0.0.1");
  if (!local) {
    throw new Error("ORDERPRO_LOAD_TARGET must be http://localhost or http://127.0.0.1.");
  }

  return raw;
}

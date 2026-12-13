const headers = { "cache-control": "no-store", "referrer-policy": "no-referrer" };
const unavailable = () => Response.json({ message: "El seguimiento no está disponible en este momento." }, { status: 503, headers });
const invalid = () => Response.json({ message: "El código o la clave de seguimiento no son válidos." }, { status: 404, headers });
const publicStates = new Set(["pending_pickup", "cargo_picked_up", "in_transit", "delivered", "cancelled"]);
const day = /^\d{4}-\d{2}-\d{2}$/;

export async function POST(request: Request) {
  const dev = process.env.NODE_ENV === "development";
  const origin = process.env.TRACKING_WEB_ORIGIN ?? (dev ? "http://localhost:3000" : "https://transfwd.pe");
  if (request.headers.get("origin") !== origin || request.headers.get("x-tf-request") !== "tracking" ||
      request.headers.get("sec-fetch-site") === "cross-site") {
    return new Response(null, { status: 403, headers });
  }
  if (!/^application\/json(?:\s*;|$)/i.test(request.headers.get("content-type") ?? "")) {
    return new Response(null, { status: 415, headers });
  }
  const limit = 4096;
  if (Number(request.headers.get("content-length")) > limit) return new Response(null, { status: 413, headers });
  const body = request.body?.getReader();
  if (!body) return invalid();
  let raw = "";
  let length = 0;
  const decoder = new TextDecoder("utf-8", { fatal: true });
  let input: unknown;
  try {
    while (true) {
      const part = await body.read();
      if (part.done) break;
      length += part.value.byteLength;
      if (length > limit) {
        await body.cancel();
        return new Response(null, { status: 413, headers });
      }
      raw += decoder.decode(part.value, { stream: true });
    }
    input = JSON.parse(raw + decoder.decode());
  } catch { return invalid(); }
  if (!input || typeof input !== "object") return invalid();
  const values = input as Record<string, unknown>;
  const code = typeof values.code === "string" ? values.code.trim().toUpperCase() : "";
  const key = typeof values.key === "string" ? values.key.trim() : "";
  const token = typeof values.turnstileToken === "string" ? values.turnstileToken : "";
  if (!/^TF-\d{6,19}$/.test(code) || !/^[\w-]{43}$/.test(key)) return invalid();
  if (!dev && !process.env.TRACKING_TURNSTILE_SITE_KEY) return unavailable();
  if (token.length > 2048 || (!dev && !token)) {
    return Response.json({ message: "Completa la verificación y vuelve a consultar." }, { status: 400, headers });
  }

  try {
    const base = new URL(process.env.TRACKING_API_URL ?? (dev ? "http://127.0.0.1:5080" : ""));
    const validProtocol = base.protocol === "https:" ||
      (dev && base.protocol === "http:" && ["localhost", "127.0.0.1"].includes(base.hostname));
    if (!validProtocol || base.username || base.password || base.pathname !== "/" || base.search || base.hash) return unavailable();
    const upstream = await fetch(new URL("/api/v1/tracking/lookup", base), {
      method: "POST", headers: { origin, "x-tf-request": "portal", "content-type": "application/json" },
      body: JSON.stringify({ code, key, turnstileToken: token || null }),
      cache: "no-store", redirect: "error", signal: AbortSignal.timeout(10000),
    });
    if (upstream.status === 404) return invalid();
    if (upstream.status === 429) return Response.json({ message: "Demasiadas consultas. Espera un momento." }, { status: 429, headers });
    if (upstream.status === 400) return Response.json({ message: "No se pudo verificar la consulta. Inténtalo nuevamente." }, { status: 400, headers });
    if (!upstream.ok) return unavailable();
    const result = await upstream.json();
    if (typeof result.code !== "string" || !/^TF-\d{6,19}$/.test(result.code) || !publicStates.has(result.state) ||
        typeof result.scheduledPickup !== "string" || !day.test(result.scheduledPickup) ||
        typeof result.scheduledDelivery !== "string" || !day.test(result.scheduledDelivery) ||
        !Array.isArray(result.milestones)) return unavailable();
    const rawMilestones: unknown[] = result.milestones;
    const milestones = rawMilestones.slice(0, 12).flatMap(item => {
      if (!item || typeof item !== "object" || !("state" in item) || typeof item.state !== "string" ||
          !publicStates.has(item.state) || !("date" in item) || typeof item.date !== "string" || !day.test(item.date)) return [];
      return [{ state: item.state, date: item.date }];
    });

    return Response.json({ code: result.code, state: result.state, scheduledPickup: result.scheduledPickup,
      scheduledDelivery: result.scheduledDelivery, milestones }, { headers });
  } catch { return unavailable(); }
}

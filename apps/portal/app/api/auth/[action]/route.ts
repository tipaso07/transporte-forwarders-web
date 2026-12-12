import { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../../lib/api";

const permitted = new Map([["login", "POST"], ["logout", "POST"], ["me", "GET"], ["change-password", "POST"], ["accept-invitation", "POST"], ["activate-driver", "POST"]]);

async function proxy(req: NextRequest, ctx: { params: Promise<{ action: string }> }) {
  const { action } = await ctx.params;
  if (permitted.get(action) !== req.method) return new Response(null, { status: 404 });
  if (req.method === "POST" && (req.headers.get("origin") !== portalOrigin() ||
      req.headers.get("sec-fetch-site") === "cross-site" || req.headers.get("x-tf-request") !== "portal"))
    return new Response(null, { status: 403 });

  try {
    const headers = new Headers({ accept: "application/json" });
    const cookie = req.cookies.get(cookieName());
    if (cookie) headers.set("cookie", cookie.name + "=" + cookie.value);
    let body: string | undefined;
    if (req.method === "POST") {
      headers.set("origin", portalOrigin());
      headers.set("x-tf-request", "portal");
      if (action === "login" || action === "change-password" || action === "accept-invitation" || action === "activate-driver") {
        if (!req.headers.get("content-type")?.toLowerCase().startsWith("application/json"))
          return new Response(null, { status: 415 });
        const length = Number(req.headers.get("content-length") ?? "0");
        if (length > 8192) return new Response(null, { status: 413 });
        // Cap the stream even when Content-Length is missing.
        const reader = req.body?.getReader();
        if (!reader) return new Response(null, { status: 400 });
        const decoder = new TextDecoder();
        let size = 0; body = "";
        while (true) {
          const item = await reader.read();
          if (item.done) break;
          size += item.value.byteLength;
          if (size > 8192) { await reader.cancel(); return new Response(null, { status: 413 }); }
          body += decoder.decode(item.value, { stream: true });
        }
        body += decoder.decode();
        headers.set("content-type", "application/json");
      }
    }
    const upstream = await fetch(apiOrigin() + "/api/v1/auth/" + action, {
      method: req.method, headers, body, cache: "no-store", redirect: "error",
      signal: AbortSignal.timeout(15000),
    });
    const outgoing = new Headers({ "cache-control": "no-store", "x-content-type-options": "nosniff" });
    if (upstream.headers.get("content-type")?.includes("application/json")) outgoing.set("content-type", "application/json");
    for (const value of upstream.headers.getSetCookie()) {
      if (value.startsWith(cookieName() + "=")) outgoing.append("set-cookie", value);
    }
    // Never return raw upstream exception details.
    if (upstream.status >= 500) return Response.json({ message: "Servicio temporalmente no disponible." }, { status: 503, headers: outgoing });
    if (upstream.status === 204) return new Response(null, { status: 204, headers: outgoing });
    return new Response(upstream.body, { status: upstream.status, headers: outgoing });
  } catch {
    return Response.json({ message: "Servicio temporalmente no disponible." }, { status: 503, headers: { "cache-control": "no-store" } });
  }
}
export const GET = proxy;
export const POST = proxy;
import { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../../lib/api";
import { customerAccessEnabled } from "../../../../lib/customer-access";
import { passwordRecoveryEnabled } from "../../../../lib/password-recovery";

const mfaCookie = process.env.NODE_ENV === "development" ? "tf.mfa.dev" : "__Host-tf.mfa";
const pendingActions = new Set(["login", "logout", "mfa-enroll", "mfa-verify", "mfa-cancel", "change-password", "reset-password"]);
const permitted = new Map([["login", "POST"], ["logout", "POST"], ["me", "GET"], ["change-password", "POST"], ["accept-invitation", "POST"], ["activate-driver", "POST"], ["request-customer-access", "POST"], ["review-customer-access", "POST"], ["mfa-enroll", "POST"], ["mfa-verify", "POST"], ["mfa-cancel", "POST"], ["forgot-password", "POST"], ["reset-password", "POST"]]);

async function proxy(req: NextRequest, ctx: { params: Promise<{ action: string }> }) {
  const { action } = await ctx.params;
  if (action === "request-customer-access" && !customerAccessEnabled())
    return new Response(null, { status: 404 });
  if ((action === "forgot-password" || action === "reset-password") && !passwordRecoveryEnabled())
    return new Response(null, { status: 404 });
  if (permitted.get(action) !== req.method) return new Response(null, { status: 404 });
  if (req.method === "POST" && (req.headers.get("origin") !== portalOrigin() ||
      req.headers.get("sec-fetch-site") === "cross-site" || req.headers.get("x-tf-request") !== "portal"))
    return new Response(null, { status: 403 });

  try {
    const headers = new Headers({ accept: "application/json" });
    const apiCookies = [req.cookies.get(cookieName())];
    if (pendingActions.has(action)) apiCookies.push(req.cookies.get(mfaCookie));
    const cookieHeader = apiCookies.flatMap(cookie => cookie ? [cookie.name + "=" + cookie.value] : []).join("; ");
    if (cookieHeader) headers.set("cookie", cookieHeader);
    let body: string | undefined;
    if (req.method === "POST") {
      headers.set("origin", portalOrigin());
      headers.set("x-tf-request", "portal");
      if (action !== "logout" && action !== "mfa-cancel") {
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
    const outgoing = new Headers({ "cache-control": "no-store", "x-content-type-options": "nosniff", "referrer-policy": "no-referrer" });
    if (upstream.headers.get("content-type")?.includes("application/json")) outgoing.set("content-type", "application/json");
    for (const value of upstream.headers.getSetCookie()) {
      if (value.startsWith(cookieName() + "=") || (pendingActions.has(action) && value.startsWith(mfaCookie + "="))) outgoing.append("set-cookie", value);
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
import { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../lib/api";

const headers = { "cache-control": "no-store", "referrer-policy": "no-referrer", "x-content-type-options": "nosniff" };

async function handle(request: NextRequest) {
  const code = request.nextUrl.searchParams.get("code") ?? "";
  if (!/^TF-\d{6,19}$/.test(code)) return new Response(null, { status: 400, headers });
  const session = request.cookies.get(cookieName());
  if (!session) return new Response(null, { status: 401, headers });
  const post = request.method === "POST";
  if (post && (request.headers.get("origin") !== portalOrigin() || request.headers.get("x-tf-request") !== "portal" ||
      request.headers.get("sec-fetch-site") === "cross-site")) return new Response(null, { status: 403, headers });
  const action = request.nextUrl.searchParams.get("action");
  if (post && action !== "rotate" && action !== "revoke") return new Response(null, { status: 400, headers });
  const version = request.nextUrl.searchParams.get("version");
  if (post && (version === null || !/^\d{1,10}$/.test(version) || Number(version) > 2147483647))
    return new Response(null, { status: 400, headers });

  try {
    const upstream = await fetch(apiOrigin() + "/api/v1/orders/" + code + "/tracking-credential" + (post ? "/" + action : ""), {
      method: request.method, headers: { cookie: session.name + "=" + session.value, origin: portalOrigin(),
        "content-type": "application/json", "x-tf-request": "portal" },
      body: post ? JSON.stringify({ version: Number(version) }) : undefined,
      cache: "no-store", redirect: "error", signal: AbortSignal.timeout(10000),
    });
    if (upstream.status >= 500) return new Response(null, { status: 503, headers });
    const type = upstream.headers.get("content-type");
    return new Response(upstream.body, { status: upstream.status, headers: type ? { ...headers, "content-type": type } : headers });
  } catch { return new Response(null, { status: 503, headers }); }
}

export const GET = handle;
export const POST = handle;

import { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../../lib/api";

async function handler(req: NextRequest, context: { params: Promise<{ resource: string }> }) {
  const { resource } = await context.params;
  if (!(req.method === "GET" ? ["accounts", "trips", "timeline"] : ["invite", "account-status", "advance", "incident", "prepare", "assign", "cancel", "reschedule", "correct", "resolve-incident"]).includes(resource)) return new Response(null, { status: 404 });
  const cookie = req.cookies.get(cookieName());
  if (!cookie) return new Response(null, { status: 401 });
  if (req.method === "POST" && (req.headers.get("origin") !== portalOrigin() ||
      req.headers.get("sec-fetch-site") === "cross-site" || req.headers.get("x-tf-request") !== "portal"))
    return new Response(null, { status: 403 });
  try {
    const headers = new Headers({ accept: "application/json", cookie: cookie.name + "=" + cookie.value });
    let body: string | undefined;
    if (req.method === "POST") {
      if (!req.headers.get("content-type")?.toLowerCase().startsWith("application/json")) return new Response(null, { status: 415 });
      const reader = req.body?.getReader();
      if (!reader) return new Response(null, { status: 400 });
      let size = 0; body = ""; const decoder = new TextDecoder();
      while (true) {
        const item = await reader.read(); if (item.done) break; size += item.value.byteLength;
        if (size > 8192) { await reader.cancel(); return new Response(null, { status: 413 }); }
        body += decoder.decode(item.value, { stream:true });
      }
      body += decoder.decode();
      headers.set("content-type", "application/json");
      headers.set("origin", portalOrigin()); headers.set("x-tf-request", "portal");
    }
    const page = Number(req.nextUrl.searchParams.get("page") ?? 1);
    const id=req.nextUrl.searchParams.get("id");
    if(resource==="timeline" && (!id||!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id)))return new Response(null,{status:400});
    const query = resource==="timeline" ? "?id="+encodeURIComponent(id!) : resource==="accounts" && Number.isInteger(page) && page > 0 ? "?page="+Math.min(page,10000) : "";
    const r = await fetch(apiOrigin() + "/api/v1/drivers/" + resource + query, {
      method: req.method, headers, body, cache: "no-store", redirect: "error", signal: AbortSignal.timeout(10000),
    });
    const out = new Headers({"cache-control":"no-store","x-content-type-options":"nosniff"});
    if(r.status >= 500) return Response.json({message:"Servicio no disponible."},{status:503,headers:out});
    if(r.headers.get("content-type")?.includes("application/json")) out.set("content-type","application/json");
    return new Response(r.body,{status:r.status,headers:out});
  } catch { return Response.json({message:"Servicio no disponible."},{status:503}); }
}
export const GET = handler;
export const POST = handler;

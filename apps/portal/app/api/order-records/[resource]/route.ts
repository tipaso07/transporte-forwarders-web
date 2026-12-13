import { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../../lib/api";

const guid = /^[a-f\d]{8}(?:-[a-f\d]{4}){3}-[a-f\d]{12}$/i;
const maxUpload = 4 * 1024 * 1024 + 32 * 1024;
const noStore = { "cache-control": "no-store", "x-content-type-options": "nosniff", "referrer-policy": "no-referrer" };
const reads = new Set(["changes", "documents", "local-file"]);
const writes = new Set(["changes", "changes-action", "upload", "documents-review", "download-link"]);

async function handler(req: NextRequest, context: { params: Promise<{ resource: string }> }) {
  const { resource } = await context.params;
  const post = req.method === "POST";
  if (!(post ? writes : reads).has(resource)) return new Response(null, { status: 404, headers: noStore });
  if (resource === "local-file" && process.env.NODE_ENV !== "development") {
    return new Response(null, { status: 404, headers: noStore });
  }

  const orderId = req.nextUrl.searchParams.get("orderId") ?? "";
  if (!guid.test(orderId)) return new Response(null, { status: 400, headers: noStore });
  const session = req.cookies.get(cookieName());
  if (!session) return new Response(null, { status: 401, headers: noStore });
  if (post && (req.headers.get("origin") !== portalOrigin() ||
      req.headers.get("sec-fetch-site") === "cross-site" || req.headers.get("x-tf-request") !== "portal")) {
    return new Response(null, { status: 403, headers: noStore });
  }

  try {
    const headers = new Headers({ accept: "application/json", cookie: session.name + "=" + session.value });
    let body: ArrayBuffer | undefined;
    if (post) {
      const upload = resource === "upload";
      const type = req.headers.get("content-type") ?? "";
      if (upload ? !/^multipart\/form-data\s*;/i.test(type) : !/^application\/json(?:\s*;|$)/i.test(type)) {
        return new Response(null, { status: 415, headers: noStore });
      }
      const limit = upload ? maxUpload : 8192;
      if (Number(req.headers.get("content-length") ?? 0) > limit) {
        return new Response(null, { status: 413, headers: noStore });
      }
      const stream = req.body?.getReader();
      if (!stream) return new Response(null, { status: 400, headers: noStore });
      const parts: Uint8Array[] = [];
      let length = 0;
      while (true) {
        const part = await stream.read();
        if (part.done) break;
        length += part.value.byteLength;
        if (length > limit) {
          await stream.cancel();
          return new Response(null, { status: 413, headers: noStore });
        }
        parts.push(part.value);
      }
      const bytes = new Uint8Array(length);
      let offset = 0;
      for (const part of parts) {
        bytes.set(part, offset);
        offset += part.byteLength;
      }
      body = bytes.buffer;
      headers.set("content-type", type);
      headers.set("origin", portalOrigin());
      headers.set("x-tf-request", "portal");
    }

    const query = new URLSearchParams();
    if (resource === "local-file") {
      const id = req.nextUrl.searchParams.get("id") ?? "";
      const token = req.nextUrl.searchParams.get("token") ?? "";
      if (!guid.test(id) || !/^[a-z\d_-]{1,512}$/i.test(token)) {
        return new Response(null, { status: 404, headers: noStore });
      }
      query.set("id", id);
      query.set("token", token);
    } else if (!post) {
      const page = Number(req.nextUrl.searchParams.get("page") ?? 1);
      if (Number.isInteger(page) && page > 0) query.set("page", String(Math.min(page, 10000)));
    }
    const upstream = await fetch(apiOrigin() + "/api/v1/order-records/" + orderId + "/" + resource + "?" + query, {
      method: req.method, headers, body, cache: "no-store", redirect: "error",
      signal: AbortSignal.timeout(resource === "upload" ? 30000 : 10000),
    });
    if (upstream.status >= 500) {
      return Response.json({ message: "Servicio temporalmente no disponible." }, { status: 503, headers: noStore });
    }
    const responseHeaders = new Headers(noStore);
    for (const key of resource === "local-file" ? ["content-type", "content-disposition"] : ["content-type"]) {
      const value = upstream.headers.get(key);
      if (value) responseHeaders.set(key, value);
    }
    return new Response(upstream.body, { status: upstream.status, headers: responseHeaders });
  } catch {
    return Response.json({ message: "Servicio temporalmente no disponible." }, { status: 503, headers: noStore });
  }
}

export const GET = handler;
export const POST = handler;

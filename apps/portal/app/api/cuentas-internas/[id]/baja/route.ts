import type { NextRequest } from "next/server";
import { apiOrigin, cookieName, portalOrigin } from "../../../../../lib/api";

export async function POST(req: NextRequest, { params }: { params: Promise<{ id: string }> }) {
  const headers = { "cache-control": "no-store", "x-content-type-options": "nosniff" };
  if (req.headers.get("origin") !== portalOrigin() ||
      req.headers.get("sec-fetch-site") === "cross-site" ||
      req.headers.get("x-tf-request") !== "portal") {
    return new Response(null, { status: 403, headers });
  }

  const cookie = req.cookies.get(cookieName());
  if (!cookie) return new Response(null, { status: 401, headers });
  const { id } = await params;
  if (!/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id)) {
    return new Response(null, { status: 404, headers });
  }

  try {
    const response = await fetch(apiOrigin() + "/api/v1/auth/staff-accounts/" + id + "/deactivate", {
      method: "POST",
      headers: {
        cookie: cookie.name + "=" + cookie.value,
        origin: portalOrigin(),
        "x-tf-request": "portal",
      },
      cache: "no-store",
      redirect: "error",
      signal: AbortSignal.timeout(10000),
    });
    if (response.status < 500) {
      const contentType = response.headers.get("content-type");
      return new Response(response.body, {
        status: response.status,
        headers: { ...headers, ...(contentType ? { "content-type": contentType } : {}) },
      });
    }
  } catch {
    // A retry is safe if the API committed before the connection dropped.
  }

  return Response.json({ message: "Servicio no disponible." }, { status: 503, headers });
}

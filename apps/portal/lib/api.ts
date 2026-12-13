import "server-only";
import { cookies } from "next/headers";
import { cache } from "react";

export type PortalSession = {
  id: string;
  name: string;
  email: string;
  roles: string[];
  companies: { id: string; name: string; role: string }[];
};

export const portalOrigin = () =>
  process.env.PORTAL_ORIGIN ?? (process.env.NODE_ENV === "development" ? "http://localhost:3001" : "https://portal.transfwd.pe");

export const cookieName = () => process.env.NODE_ENV === "development" ? "tf.portal.dev" : "__Host-tf.portal";

export function apiOrigin() {
  const raw = process.env.PORTAL_API_URL ?? (process.env.NODE_ENV === "development" ? "http://127.0.0.1:5080" : "");
  if (!raw) throw new Error("Backend not configured");
  const url = new URL(raw);
  const local = url.hostname === "localhost" || url.hostname === "127.0.0.1";
  if (url.username || url.password || url.pathname !== "/" || url.search || url.hash ||
      (url.protocol !== "https:" && !(process.env.NODE_ENV === "development" && local && url.protocol === "http:"))) {
    throw new Error("Invalid backend origin");
  }
  return url.origin;
}

export async function privateApi(path: string): Promise<Response> {
  const cookie = (await cookies()).get(cookieName());
  if (!cookie) return new Response(null, { status: 401 });
  return fetch(apiOrigin() + path, {
    headers: { cookie: cookie.name + "=" + cookie.value },
    cache: "no-store", redirect: "error", signal: AbortSignal.timeout(10000),
  });
}

export const getSession = cache(async (): Promise<PortalSession | null> => {
  const response = await privateApi("/api/v1/auth/me");
  if (response.status === 401 || response.status === 403) return null;
  if (!response.ok) throw new Error("Session service unavailable");
  return response.json() as Promise<PortalSession>;
});

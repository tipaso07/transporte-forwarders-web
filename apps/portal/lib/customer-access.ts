import "server-only";

export function customerAccessEnabled() {
  return process.env.NODE_ENV === "development" ||
    (process.env.PORTAL_ENABLE_CUSTOMER_ACCESS_REQUESTS === "true" && Boolean(process.env.TURNSTILE_SITE_KEY));
}

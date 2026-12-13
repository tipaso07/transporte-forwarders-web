import "server-only";

export function localPasswordRecoveryEnabled() {
  return process.env.NODE_ENV === "development" && process.env.PORTAL_ENABLE_LOCAL_RECOVERY === "true";
}

export function passwordRecoveryEnabled() {
  return localPasswordRecoveryEnabled() ||
    (process.env.NODE_ENV === "production" && process.env.PORTAL_ENABLE_PASSWORD_RECOVERY === "true" &&
      Boolean(process.env.TURNSTILE_SITE_KEY));
}

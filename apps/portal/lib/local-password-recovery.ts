import "server-only";

export function localPasswordRecoveryEnabled() {
  return process.env.NODE_ENV === "development" && process.env.PORTAL_ENABLE_LOCAL_RECOVERY === "true";
}

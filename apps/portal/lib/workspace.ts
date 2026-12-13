import type { PortalSession } from "./api";

type Workspace = "clientes" | "intranet";
type Permission = "workspace" | "commercial" | "operations" | "staff" | "administrator";

export function resolveWorkspace(session: PortalSession): Workspace | null {
  if (session.roles.includes("Driver")) return null;
  if (session.roles.includes("Operations") || session.roles.includes("Administrator")) return "intranet";
  return session.companies.length === 1 ? "clientes" : null;
}

export function canOpenWorkspacePage(session: PortalSession, area: Workspace, permission: Permission) {
  if (resolveWorkspace(session) !== area) return false;
  const operations = session.roles.includes("Operations");
  const administrator = session.roles.includes("Administrator");
  switch (permission) {
    case "workspace": return true;
    case "commercial": return area === "clientes" || operations;
    case "operations": return operations;
    case "staff": return operations || administrator;
    case "administrator": return administrator;
  }
}

export function workspacePath(session: PortalSession, section = "") {
  const area = resolveWorkspace(session);
  return area ? `/${area}${section ? "/" + section : ""}` : "/";
}

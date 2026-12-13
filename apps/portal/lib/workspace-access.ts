import "server-only";
import { notFound, redirect } from "next/navigation";
import { getSession } from "./api";
import { canOpenWorkspacePage, resolveWorkspace, workspacePath } from "./workspace";

type Workspace = NonNullable<ReturnType<typeof resolveWorkspace>>;
type Permission = Parameters<typeof canOpenWorkspacePage>[2];

export async function requirePortalSession() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if (session.roles.includes("Driver")) redirect("/conductor/inicio");
  return session;
}

export async function requireWorkspacePage(area: Workspace, permission: Permission) {
  const session = await requirePortalSession();
  if (!canOpenWorkspacePage(session, area, permission)) notFound();
  return session;
}

export async function redirectLegacyWorkspace(section: string, permission: Permission) {
  const session = await requirePortalSession();
  const area = resolveWorkspace(session);
  if (!area || !canOpenWorkspacePage(session, area, permission)) notFound();
  redirect(workspacePath(session, section));
}

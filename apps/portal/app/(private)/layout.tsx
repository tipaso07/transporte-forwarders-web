import { notFound } from "next/navigation";
import { requirePortalSession } from "../../lib/workspace-access";
import { resolveWorkspace } from "../../lib/workspace";
import PortalShell from "./portal-shell";

export default async function PrivateLayout({ children }: { children: React.ReactNode }) {
  const session = await requirePortalSession();
  if (!resolveWorkspace(session)) notFound();
  return <PortalShell session={session}>{children}</PortalShell>;
}

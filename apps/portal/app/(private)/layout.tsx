import { redirect } from "next/navigation";
import { getSession } from "../../lib/api";
import PortalShell from "./portal-shell";

export default async function PrivateLayout({ children }: { children: React.ReactNode }) {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if(session.roles.includes("Driver"))redirect("/conductor/inicio");
  return <PortalShell session={session}>{children}</PortalShell>;
}
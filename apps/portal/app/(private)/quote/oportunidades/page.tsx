import { notFound, redirect } from "next/navigation";
import { getSession } from "../../../../lib/api";
import SpotWorkspace from "./spot-workspace";

export default async function SpotQuote() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  const operations = session.roles.includes("Operations");
  if (!operations && session.companies.length !== 1) notFound();
  return <SpotWorkspace operations={operations} />;
}

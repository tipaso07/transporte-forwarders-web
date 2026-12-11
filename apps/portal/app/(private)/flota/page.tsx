import { notFound, redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import FleetManager from "./fleet-manager";

export default async function FleetPage() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if (!session.roles.includes("Operations")) notFound();
  return <><div className="pageHeading"><h1>Flota</h1></div><FleetManager /></>;
}
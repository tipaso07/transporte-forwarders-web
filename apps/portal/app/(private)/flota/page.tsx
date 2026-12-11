import { notFound, redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import FleetManager from "./fleet-manager";

export default async function FleetPage() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if (!session.roles.includes("Operations")) notFound();
  return <><h1>Flota</h1><p className="appIntro">Registra los tipos y unidades que se utilizarán para calcular las cotizaciones.</p><FleetManager /></>;
}
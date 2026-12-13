import { notFound, redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import TariffManager from "./tariff-manager";
export default async function Tariffs() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if (!session.roles.includes("Operations")) notFound();
  return <TariffManager />;
}

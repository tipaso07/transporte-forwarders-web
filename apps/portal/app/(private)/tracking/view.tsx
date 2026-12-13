import { notFound,redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import OrderManager from "./order-manager";
export default async function Tracking() {
  const session=await getSession().catch(()=>null);
  if(!session)redirect("/");
  const operations=session.roles.includes("Operations");
  if(!operations&&!session.companies.length)notFound();
  return <OrderManager operations={operations}/>;
}

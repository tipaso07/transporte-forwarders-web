import { notFound,redirect } from "next/navigation";
import { getSession } from "../../../../lib/api";
import RequestManager from "./request-manager";
export default async function Requests() {
  const session=await getSession().catch(()=>null);
  if(!session)redirect("/");
  const operations=session.roles.includes("Operations");
  if(!operations&&!session.companies.length)notFound();
  return <RequestManager operations={operations}/>;
}

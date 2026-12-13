import { redirect, notFound } from "next/navigation";
import { getSession } from "../../../../lib/api";
import QuoteEstimator from "./quote-estimator";
export default async function StandardQuote() {
  const session=await getSession().catch(()=>null);
  if(!session)redirect("/");
  if(!session.roles.includes("Operations")&&!session.companies.length)notFound();
  return <QuoteEstimator canRequest={!session.roles.includes("Operations") && session.companies.length === 1}/>;
}

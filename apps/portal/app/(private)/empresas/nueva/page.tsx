import {notFound,redirect} from "next/navigation";
import {getSession} from "../../../../lib/api";
import CompanyForm from "./company-form";
export default async function NewCompany(){const session=await getSession().catch(()=>null);if(!session)redirect("/");if(!session.roles.includes("Administrator"))notFound();return <><div className="pageHeading"><h1>Registrar empresa</h1><p>Agrega una organización al portal.</p></div><CompanyForm/></>}
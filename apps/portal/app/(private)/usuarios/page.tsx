import {notFound,redirect} from "next/navigation";
import {getSession} from "../../../lib/api";
import {listMembers} from "../../../lib/companies";
import MembersTable from "./members-table";
export default async function Users(){
 const session=await getSession().catch(()=>null);if(!session)redirect("/");
 const companies=session.companies.filter(x=>x.role==="CustomerAdministrator");if(!companies.length)notFound();
 const items=await Promise.all(companies.map(async c=>({company:c,members:await listMembers(c.id).catch(()=>null)})));
 return <><div className="pageHeading"><h1>Mi empresa y usuarios</h1><p>Consulta las cuentas que tienen acceso a tu organización.</p></div>{items.map(x=>x.members?<MembersTable key={x.company.id} title={x.company.name} members={x.members}/>:<section className="appPanel" key={x.company.id}><h2>{x.company.name}</h2><p role="alert">No se pudo cargar el listado.</p></section>)}</>;
}
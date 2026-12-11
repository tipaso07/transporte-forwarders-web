import { notFound,redirect } from "next/navigation";
import { getSession } from "../../../../lib/api";
import { listMembers } from "../../../../lib/companies";
import MembersTable from "../../usuarios/members-table";
export default async function CompanyUsers({params}:{params:Promise<{id:string}>}){
 const session=await getSession().catch(()=>null);if(!session)redirect("/");if(!session.roles.includes("Administrator"))notFound();
 const {id}=await params;if(!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(id))notFound();
 const members=await listMembers(id).catch(()=>null);if(!members)notFound();
 return <><div className="pageHeading"><h1>Usuarios de la empresa</h1><p>Accesos y roles de la organización seleccionada.</p></div><MembersTable members={members}/></>;
}
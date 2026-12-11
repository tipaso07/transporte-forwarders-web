import { notFound,redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import { listCompanies } from "../../../lib/companies";
import Link from "next/link";
export default async function Companies(){
 const session=await getSession().catch(()=>null);if(!session)redirect("/");if(!session.roles.includes("Administrator"))notFound();
 const result=await listCompanies().catch(()=>null);
 return <><div className="pageHeading"><h1>Empresas</h1><p>Organizaciones registradas y acceso a sus usuarios.</p></div>
 <section className="appPanel"><div className="panelHeading"><h2>Empresas registradas</h2><Link className="textAction" href="/empresas/nueva">Registrar empresa</Link></div>
 {!result?<p role="alert">No se pudo cargar el listado.</p>:result.items.length===0?<p>No hay empresas registradas.</p>:<div className="tableScroll"><table className="portalTable"><thead><tr><th>Razón social</th><th>País</th><th>Identificación fiscal</th><th>Estado</th><th>Usuarios</th></tr></thead><tbody>{result.items.map(c=><tr key={c.id}><td>{c.name}</td><td>{c.countryCode}</td><td>{c.taxId}</td><td>{c.isActive?"Activa":"Inactiva"}</td><td><Link className="textAction" href={"/empresas/"+c.id}>Ver usuarios</Link></td></tr>)}</tbody></table></div>}
 {result?.hasMore&&<p className="fieldHint">Se muestran las primeras 50 empresas.</p>}</section></>;
}
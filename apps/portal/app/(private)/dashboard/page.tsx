import Link from "next/link";
import { redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import { Icon, type IconName } from "../icons";

export default async function Dashboard() {
  const session=await getSession().catch(()=>null); if(!session)redirect("/");
  const admin=session.roles.includes("Administrator"),operations=session.roles.includes("Operations"),customerAdmin=session.companies.some(c=>c.role==="CustomerAdministrator");
  const labels=admin?["Empresas registradas","Usuarios","Permisos","Auditoría"]:operations?["Pedidos por atender","Unidades disponibles","En tránsito","Solicitudes pendientes"]:["Pedidos activos","En tránsito","Entregados","Cotizaciones pendientes"];
  const links:{href:string;label:string;icon:IconName;description:string}[]=admin?[{href:"/empresas",label:"Gestionar empresas",icon:"company",description:"Consulta y registra las organizaciones del portal."}]:operations?[{href:"/flota",label:"Flota",icon:"truck",description:"Registra unidades, modelos y capacidades."},{href:"/tracking",label:"Seguimiento",icon:"tracking",description:"Consulta el módulo de operaciones."}]:[{href:"/quote/estandar",label:"Cotización estándar",icon:"quote",description:"Consulta alternativas para tu próxima operación."},{href:"/tracking",label:"Mis pedidos",icon:"tracking",description:"Revisa el estado de tus servicios."}];
  if(customerAdmin)links.push({href:"/usuarios",label:"Usuarios de mi empresa",icon:"users",description:"Consulta las cuentas autorizadas de tu organización."});
  return <><div className="pageHeading"><h1>Inicio</h1><p>{admin?"Administración del portal":operations?"Panel de operaciones":session.companies[0]?.name??"Panel de cliente"}</p></div>
    <section className="metricGrid" aria-label="Indicadores">{labels.map(label=><article key={label}><span>{label}</span><strong>—</strong><small>Sin datos disponibles</small></article>)}</section>
    <section className="appPanel quickPanel"><h2>Accesos rápidos</h2><div className="quickGrid">{links.map(l=><Link key={l.href} href={l.href}><Icon name={l.icon}/><div><strong>{l.label}</strong><span>{l.description}</span></div><Icon name="chevron"/></Link>)}</div></section>
    <section className="appPanel activityPanel"><h2>{admin?"Actividad de administración":operations?"Actividad operativa":"Actividad reciente"}</h2><div className="emptyState"><Icon name={admin?"shield":"tracking"}/><p>El historial se mostrará cuando estén disponibles los registros del módulo.</p></div></section></>;
}
import Link from "next/link";
import { redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import { Icon, type IconName } from "../icons";

type Metric = { label: string; icon: IconName };
type Shortcut = { href: string; label: string; icon: IconName };
export default async function Dashboard() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  const admin = session.roles.includes("Administrator");
  const operations = session.roles.includes("Operations");
  const customerAdmin = session.companies.some(c => c.role === "CustomerAdministrator");
  const metrics: Metric[] = admin
    ? [{label:"Empresas registradas",icon:"company"},{label:"Usuarios",icon:"users"},{label:"Permisos",icon:"shield"},{label:"Auditoría",icon:"quote"}]
    : operations
    ? [{label:"Pedidos por atender",icon:"quote"},{label:"Unidades disponibles",icon:"truck"},{label:"En tránsito",icon:"tracking"},{label:"Solicitudes pendientes",icon:"quote"}]
    : [{label:"Pedidos activos",icon:"quote"},{label:"En tránsito",icon:"truck"},{label:"Entregados",icon:"shield"},{label:"Cotizaciones pendientes",icon:"quote"}];
  const links: Shortcut[] = admin
    ? [{href:"/empresas",label:"Empresas",icon:"company"}]
    : operations
    ? [{href:"/flota",label:"Flota",icon:"truck"},{href:"/tracking",label:"Seguimiento",icon:"tracking"}]
    : [{href:"/quote/estandar",label:"Cotización estándar",icon:"quote"},{href:"/quote/oportunidades",label:"Cotización de oportunidad",icon:"truck"},{href:"/tracking",label:"Mis pedidos",icon:"tracking"}];
  if (customerAdmin) links.push({href:"/usuarios",label:"Usuarios de mi empresa",icon:"users"});
  return <>
    <div className="pageHeading dashboardHeading"><h1 className="sr-only">Inicio</h1>{session.companies.length > 0 && <span className="workspaceCompany"><Icon name="company"/>{session.companies[0].name}</span>}</div>
    <section className="metricGrid" aria-label="Indicadores">
      {metrics.map(m => <article key={m.label}><div className="metricContent"><div className="metricLabel"><Icon name={m.icon}/><span>{m.label}</span></div><strong aria-label="Sin datos disponibles">—</strong></div></article>)}
    </section>
    <div className="dashboardColumns">
      <section className="appPanel activityPanel"><h2>{admin?"Actividad de administración":operations?"Actividad operativa":"Actividad reciente"}</h2><div className="dashboardEmpty"><Icon name="tracking"/><p>Sin actividad disponible</p></div></section>
      <section className="appPanel quickPanel"><h2>Accesos rápidos</h2><div className="quickGrid">{links.map(l => <Link key={l.href} href={l.href}><span className="shortcutIcon"><Icon name={l.icon}/></span><strong>{l.label}</strong><Icon name="chevron"/></Link>)}</div></section>
    </div>
  </>;
}

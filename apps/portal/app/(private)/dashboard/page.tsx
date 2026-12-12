import { redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import { Icon, type IconName } from "../icons";

type Metric = { label: string; icon: IconName };
export default async function Dashboard() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  const admin = session.roles.includes("Administrator");
  const operations = session.roles.includes("Operations");
  const metrics: Metric[] = admin
    ? [{label:"Empresas registradas",icon:"company"},{label:"Usuarios",icon:"users"},{label:"Permisos",icon:"shield"},{label:"Auditoría",icon:"quote"}]
    : operations
    ? [{label:"Pedidos por atender",icon:"quote"},{label:"Unidades disponibles",icon:"truck"},{label:"En tránsito",icon:"tracking"},{label:"Solicitudes pendientes",icon:"quote"}]
    : [{label:"Pedidos activos",icon:"quote"},{label:"En tránsito",icon:"truck"},{label:"Entregados",icon:"shield"},{label:"Cotizaciones pendientes",icon:"quote"}];
  return <>
    <div className="pageHeading dashboardHeading">{session.companies.length > 0 && <span className="workspaceCompany"><Icon name="company"/>{session.companies[0].name}</span>}</div>
    <section className="metricGrid" aria-label="Indicadores">
      {metrics.map(m => <article key={m.label}><div className="metricContent"><div className="metricLabel"><Icon name={m.icon}/><span>{m.label}</span></div><strong aria-label="Sin datos disponibles">—</strong></div></article>)}
    </section>
  </>;
}

import { redirect } from "next/navigation";
import { getSession, privateApi } from "../../../lib/api";
import { Icon, type IconName } from "../icons";

type Metric = { key: string; label: string; icon: IconName };
const customerMetrics: Metric[] = [
  { key: "activeOrders", label: "Pedidos activos", icon: "quote" },
  { key: "inTransit", label: "En tránsito", icon: "truck" },
  { key: "deliveredOrders", label: "Entregados este mes", icon: "shield" },
  { key: "pendingQuotes", label: "Cotizaciones pendientes", icon: "quote" },
];
const operationsMetrics: Metric[] = [
  { key: "awaitingAction", label: "Pedidos por atender", icon: "quote" },
  { key: "availableVehicles", label: "Unidades disponibles", icon: "truck" },
  { key: "inTransit", label: "En tránsito", icon: "tracking" },
  { key: "pendingQuotes", label: "Cotizaciones pendientes", icon: "quote" },
];
const adminMetrics: Metric[] = [
  { key: "companies", label: "Empresas activas", icon: "company" },
  { key: "activeUsers", label: "Usuarios activos", icon: "users" },
  { key: "roleCount", label: "Roles", icon: "shield" },
  { key: "auditEvents", label: "Acciones auditadas este mes", icon: "quote" },
];

export default async function Dashboard() {
  const session = await getSession().catch(() => null);
  if (!session) redirect("/");
  if (session.roles.includes("Driver")) redirect("/conductor/inicio");
  const metrics = session.roles.includes("Administrator") ? adminMetrics :
    session.roles.includes("Operations") ? operationsMetrics : customerMetrics;
  const data: Record<string, unknown> | null = await privateApi("/api/v1/dashboard/metrics")
    .then(response => response.ok ? response.json() : null).catch(() => null);
  const format = new Intl.NumberFormat("es-PE");
  return <>
    {session.companies.length > 0 && <div className="pageHeading dashboardHeading">
      <span className="workspaceCompany"><Icon name="company" />{session.companies[0].name}</span>
    </div>}
    {!data && <p role="status" className="loginError">No se pudieron cargar los indicadores. Vuelve a intentar en unos minutos.</p>}
    <section className="metricGrid" aria-label="Indicadores">
      {metrics.map(item => {
        const value = data?.[item.key];
        return <article key={item.key}><div className="metricContent">
          <div className="metricLabel"><Icon name={item.icon} /><span>{item.label}</span></div>
          <strong aria-label={typeof value === "number" ? undefined : "Dato no disponible"}>
            {typeof value === "number" ? format.format(value) : "—"}
          </strong>
        </div></article>;
      })}
    </section>
  </>;
}

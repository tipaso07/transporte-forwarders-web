import Link from "next/link";
import { privateApi } from "../../../../lib/api";
import { compliancePath } from "./types";

type Counts = { expired: number; within7: number; within15: number; within30: number };

export default async function ComplianceAlerts() {
  const counts: Counts | null = await privateApi("/api/v1/compliance/alerts")
    .then(response => response.ok ? response.json() : null).catch(() => null);
  const ranges = counts ? [
    { label: "Vencidos", count: counts.expired },
    { label: "Vencen en 0 a 7 días", count: counts.within7 },
    { label: "Vencen en 8 a 15 días", count: counts.within15 },
    { label: "Vencen en 16 a 30 días", count: counts.within30 },
  ] : [];
  const visible = ranges.filter(range => range.count > 0);

  return <section className="appPanel">
    <div className="panelHeading"><h2>Alertas de vencimiento</h2><Link className="textAction" href={compliancePath}>Ver vencimientos</Link></div>
    {!counts ? <p role="status">No se pudieron cargar los avisos.</p> : visible.length === 0
      ? <p>No hay documentos registrados vencidos ni por vencer en los próximos 30 días.</p>
      : <ul className="complianceAlerts">{visible.map(range => <li key={range.label}><strong>{range.count}</strong> {range.label}</li>)}</ul>}
  </section>;
}

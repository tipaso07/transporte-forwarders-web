import Link from "next/link";
import { notFound } from "next/navigation";
import { privateApi } from "../../../../lib/api";
import { requireWorkspacePage } from "../../../../lib/workspace-access";
import RecordForm from "./record-form";
import { compliancePath, expiryDate, kinds, recordedDate, type History, type Kind, type Records } from "./types";

const filters = {
  all: "Todos",
  upcoming: "Por vencer en 30 días",
  expired: "Vencidos",
  current: "Vigentes fuera del plazo de aviso",
  missing: "Sin registro",
} as const;
type Filter = keyof typeof filters;
type Search = Record<string, string | string[] | undefined>;

function pageNumber(value: unknown) {
  return typeof value === "string" && /^\d{1,5}$/.test(value) ? Math.min(10000, Math.max(1, Number(value))) : 1;
}

function statusLabel(today: string, expiry: string | null) {
  if (!expiry) return "Sin registro";
  const days = (Date.parse(expiry) - Date.parse(today)) / 86400000;
  if (days < 0) return "Vencido";
  if (days === 0) return "Vence hoy";
  if (days <= 30) return days === 1 ? "Vence mañana" : `Vence en ${days} días`;
  return "Vigente";
}

export default async function Page({ searchParams }: { searchParams: Promise<Search> }) {
  const session = await requireWorkspacePage("intranet", "staff");
  const query = await searchParams;
  const kind: Kind = typeof query.kind === "string" && Object.hasOwn(kinds, query.kind) ? query.kind as Kind : "soat";
  const status: Filter = typeof query.status === "string" && Object.hasOwn(filters, query.status) ? query.status as Filter : "all";
  const page = pageNumber(query.page);
  const listQuery = new URLSearchParams({ kind, status, page: String(page) });
  const canRecord = kind === "license" || session.roles.includes("Operations");

  if (typeof query.subject === "string") {
    if (!/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(query.subject)) notFound();
    const historyPage = pageNumber(query.history);
    const historyQuery = new URLSearchParams({ kind, subjectId: query.subject, page: String(historyPage) });
    const response = await privateApi("/api/v1/compliance/history?" + historyQuery).catch(() => null);
    if (response?.status === 404) notFound();
    const history: History | null = response?.ok ? await response.json() : null;
    const detailQuery = new URLSearchParams(listQuery);
    detailQuery.set("subject", query.subject);
    const detailUrl = (next: number) => {
      detailQuery.set("history", String(next));
      return compliancePath + "?" + detailQuery.toString();
    };
    return <>
      <section className="appPanel">
        <div className="panelHeading">
          <h2>{kinds[kind]}{history && " · " + history.subject.label}</h2>
          <Link className="textAction" href={compliancePath + "?" + listQuery}>Volver al listado</Link>
        </div>
        {!history ? <p role="alert">No se pudo cargar el documento.</p>
          : canRecord && <RecordForm key={kind + history.subject.subjectId} kind={kind} subject={history.subject} />}
      </section>
      {history && <section className="appPanel">
        <h2>Historial</h2>
        {history.items.length === 0 ? <p>Aún no hay registros.</p> : <div className="tableScroll">
          <table className="portalTable"><thead><tr><th>Número</th>{kind === "license" && <th>Categoría</th>}
            <th>Vencimiento</th><th>Registro</th><th>Versión</th></tr></thead>
            <tbody>{history.items.map((item, index) => <tr key={item.recordedAt + ":" + index}>
              <td>{item.documentNumber}</td>
              {kind === "license" && <td>{item.licenseCategory}</td>}
              <td>{expiryDate(item.expiresOn)}</td><td>{recordedDate(item.recordedAt)}</td>
              <td>{item.isCurrent ? "Actual" : "Anterior"}</td>
            </tr>)}</tbody>
          </table>
        </div>}
        {(historyPage > 1 || history.hasMore) && <nav className="fleetConfirmActions" aria-label="Páginas del historial">
          {historyPage > 1 && <Link className="textAction" href={detailUrl(historyPage - 1)}>Anterior</Link>}
          {history.hasMore && historyPage < 10000 && <Link className="textAction" href={detailUrl(historyPage + 1)}>Siguiente</Link>}
        </nav>}
      </section>}
    </>;
  }

  const records: Records | null = await privateApi("/api/v1/compliance/records?" + listQuery)
    .then(response => response.ok ? response.json() : null).catch(() => null);
  const pageUrl = (next: number) => compliancePath + "?" + new URLSearchParams({ kind, status, page: String(next) });
  return <section className="appPanel">
    <div className="panelHeading"><h2>Documentos de flota y conductores</h2></div>
    <form className="fleetForm complianceFilters" action={compliancePath}>
      <label>Documento<select name="kind" defaultValue={kind}>{Object.entries(kinds).map(([value, label]) =>
        <option key={value} value={value}>{label}</option>)}</select></label>
      <label>Estado<select name="status" defaultValue={status}>{Object.entries(filters).map(([value, label]) =>
        <option key={value} value={value}>{label}</option>)}</select></label>
      <button type="submit">Filtrar</button>
    </form>
    {!records ? <p role="alert">No se pudo cargar el listado de vencimientos.</p> : records.items.length === 0
      ? <p>No hay resultados para este filtro.</p>
      : <div className="tableScroll"><table className="portalTable">
        <thead><tr><th>{kind === "license" ? "Conductor" : "Placa"}</th><th>Vencimiento</th><th>Estado</th><th>Documento</th></tr></thead>
        <tbody>{records.items.map(row => <tr key={row.subjectId}>
          <td>{row.label}</td><td>{row.expiresOn ? expiryDate(row.expiresOn) : "—"}</td>
          <td>{statusLabel(records.today, row.expiresOn)}</td>
          <td><Link className="textAction" href={compliancePath + "?" + new URLSearchParams({ kind, status, page: String(page), subject: row.subjectId })}>
            {canRecord ? row.currentId ? "Gestionar" : "Registrar" : "Ver historial"}
          </Link></td>
        </tr>)}</tbody>
      </table></div>}
    {(page > 1 || records?.hasMore) && <nav className="fleetConfirmActions" aria-label="Páginas del listado">
      {page > 1 && <Link className="textAction" href={pageUrl(page - 1)}>Anterior</Link>}
      {records?.hasMore && page < 10000 && <Link className="textAction" href={pageUrl(page + 1)}>Siguiente</Link>}
    </nav>}
  </section>;
}

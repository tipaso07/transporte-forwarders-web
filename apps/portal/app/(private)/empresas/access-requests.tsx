"use client";

import Link from "next/link";
import { useState } from "react";

export type AccessRequest = {
  id: string;
  legalName: string;
  countryCode: string;
  taxId: string;
  contactName: string;
  email: string;
  phone: string;
  createdAt: string;
};

const requestDate = new Intl.DateTimeFormat("es-PE", { dateStyle: "short", timeZone: "America/Lima" });

export default function AccessRequests({ items, hasMore }: { items: AccessRequest[]; hasMore: boolean }) {
  const [completed, setCompleted] = useState<Record<string, { companyId: string | null }>>({});
  const [decision, setDecision] = useState<{ id: string; approve: boolean } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function review() {
    if (!decision || busy) return;
    const { id, approve } = decision;
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/auth/review-customer-access", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ id, approve }),
      });
      const result = await response.json().catch(() => null);
      if (!response.ok) {
        setError(result?.message ?? (response.status === 409 ? "La solicitud cambió. Actualiza el listado y vuelve a revisar." :
          "No se pudo guardar la decisión."));
        return;
      }
      setCompleted(previous => ({ ...previous, [id]: { companyId: result.companyId } }));
      setDecision(null);
    } catch {
      setError("No se pudo conectar con el portal.");
    } finally {
      setBusy(false);
    }
  }

  if (!items.length) return <p>No hay solicitudes pendientes.</p>;

  return <>
    <div className="tableScroll"><table className="portalTable"><thead><tr>
      <th>Empresa</th><th>Contacto</th><th>Recibida</th><th>Revisión</th>
    </tr></thead><tbody>{items.map(item => {
      const reviewed = completed[item.id];
      return <tr key={item.id}>
        <td><strong>{item.legalName}</strong><br />{item.countryCode === "PE" ? "Perú" : "Bolivia"} · {item.taxId}</td>
        <td>{item.contactName}<br />{item.email}<br />{item.phone}</td>
        <td>{requestDate.format(new Date(item.createdAt))}</td>
        <td>{reviewed ? <div role="status">{reviewed.companyId ? <>
          Solicitud aprobada · <Link className="textAction" href={"/intranet/empresas/" + reviewed.companyId}>Gestionar cuenta</Link>
        </> : "Solicitud rechazada"}</div> : <div className="fleetConfirmActions">
          <button type="button" className="fleetAction" disabled={busy} onClick={() => { setError(""); setDecision({ id: item.id, approve: true }); }}>Aprobar</button>
          <button type="button" className="fleetAction fleetActionDanger" disabled={busy} onClick={() => { setError(""); setDecision({ id: item.id, approve: false }); }}>Rechazar</button>
        </div>}</td>
      </tr>;
    })}</tbody></table></div>
    {hasMore && <p className="fieldHint">Se muestran las primeras 50 solicitudes. Actualiza la página después de revisarlas.</p>}
    {decision && <div className="fleetConfirm">
      <div><strong>{decision.approve ? "Aprobar solicitud" : "Rechazar solicitud"} de {items.find(item => item.id === decision.id)?.legalName}</strong>
        <p>{decision.approve ? "Verifica el contacto por un canal de la empresa. Podrás emitir su invitación desde Gestionar cuenta." : "La solicitud se cerrará sin conceder acceso."}</p>
        {error && <p className="loginError" role="alert">{error}</p>}
      </div>
      <div className="fleetConfirmActions">
        <button type="button" className="fleetAction" disabled={busy} onClick={() => setDecision(null)}>Cancelar</button>
        <button type="button" className="fleetConfirmPrimary" disabled={busy} onClick={review}>{busy ? "Guardando…" : "Confirmar"}</button>
      </div>
    </div>}
  </>;
}

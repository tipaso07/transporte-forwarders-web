"use client";

import { useState, type FormEvent } from "react";

type Order = { id: string; version: number; state: string; driverId: string | null; pickupDate: string; deliveryDate: string };
type Incident = { incidentId: string; occurredAt: string };
type Action = "cancel" | "reschedule" | "correct" | "resolve-incident";

const preservice = new Set(["request_registered", "service_confirmed", "pickup_scheduled", "unit_assigned"]);
const labels: Record<Action, string> = {
  cancel: "Cancelar pedido", reschedule: "Reprogramar pedido",
  correct: "Corregir último hito", "resolve-incident": "Resolver incidencia",
};
const confirmation: Record<Action, string> = {
  cancel: "Se liberará la reserva de la unidad y el pedido dejará de estar activo.",
  reschedule: "Comprobaremos la disponibilidad de la unidad para las nuevas fechas.",
  correct: "El pedido volverá al estado anterior. El hito original y la corrección quedarán en el historial.",
  "resolve-incident": "La incidencia quedará cerrada con el motivo indicado.",
};

export default function OrderExceptions({ order, incidents, onChanged }: { order: Order; incidents: Incident[]; onChanged: () => void }) {
  const [action, setAction] = useState<Action | null>(null);
  const [incident, setIncident] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const beforePickup = preservice.has(order.state);
  const canCorrect = order.state === "cargo_picked_up" || order.state === "in_transit";

  if (!beforePickup && !canCorrect && incidents.length === 0) return null;

  function choose(next: Action, incidentId = "") {
    setAction(next);
    setIncident(incidentId);
    setError("");
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!action || busy) return;
    const data = new FormData(event.currentTarget);
    const payload = { id: order.id, version: order.version, reason: data.get("reason"),
      ...(action === "reschedule" ? { pickupDate: data.get("pickup"), deliveryDate: data.get("delivery") } : {}),
      ...(action === "resolve-incident" ? { incidentId: incident } : {}),
    };
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/drivers/" + action, {
        method: "POST", headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify(payload),
      });
      if (!response.ok) {
        setError((await response.json().catch(() => null))?.message ?? "No se pudo actualizar el pedido.");
        return;
      }
      setAction(null);
      onChanged();
    } catch { setError("No se pudo confirmar la actualización. Consulta el pedido antes de reintentar."); }
    finally { setBusy(false); }
  }

  return <details className="orderRecordSection">
    <summary>Cambios operativos</summary>
    <div className="orderRecordContents">
      <div className="orderRecordActions">
        {beforePickup && <>
          <button type="button" className="fleetAction" disabled={busy} onClick={() => choose("reschedule")}>{labels.reschedule}</button>
          <button type="button" className="fleetAction" disabled={busy} onClick={() => choose("cancel")}>{labels.cancel}</button>
        </>}
        {canCorrect && <button type="button" className="fleetAction" disabled={busy} onClick={() => choose("correct")}>{labels.correct}</button>}
      </div>
      {incidents.length > 0 && <ul className="orderRecordList">{incidents.map(item => <li key={item.incidentId}>
        <div className="orderRecordHeading"><strong>Incidencia pendiente</strong>
          <time dateTime={item.occurredAt}>{new Date(item.occurredAt).toLocaleString("es-PE", { timeZone: "America/Lima" })}</time></div>
        <button type="button" className="fleetAction" disabled={busy} onClick={() => choose("resolve-incident", item.incidentId)}>Resolver incidencia</button>
      </li>)}</ul>}
      {action && <form key={action + incident} className="fleetForm quoteForm orderRecordForm" onSubmit={submit}>
        <h3 className="quoteWide">{labels[action]}</h3>
        <p className="quoteWide">{confirmation[action]}{action === "reschedule" && order.driverId ? " Tendrás que volver a asignar un conductor." : ""}</p>
        {action === "reschedule" && <>
          <label>Nuevo recojo<input type="date" name="pickup" required defaultValue={order.pickupDate} disabled={busy} /></label>
          <label>Nueva entrega<input type="date" name="delivery" required defaultValue={order.deliveryDate} disabled={busy} /></label>
        </>}
        <label className="quoteWide">Motivo<textarea name="reason" rows={2} maxLength={300} required disabled={busy} /></label>
        <div className="quoteFormActions">
          <button type="button" className="quoteClear" onClick={() => setAction(null)} disabled={busy}>Volver</button>
          <button disabled={busy}>{busy ? "Guardando…" : "Confirmar cambio"}</button>
        </div>
      </form>}
      {error && <p className="loginError" role="alert">{error}</p>}
    </div>
  </details>;
}

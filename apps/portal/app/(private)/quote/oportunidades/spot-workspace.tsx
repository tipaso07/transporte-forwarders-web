"use client";

import { useEffect, useId, useState, type FormEvent } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { createRequestId } from "../../../../lib/request-id";

type Opportunity = { id: string; origin: string; destination: string; availableFrom: string; availableUntil: string;
  expiresOn: string; maxWeightKg: number; maxVolumeM3: number; orderNumber?: number; state?: string };
type Order = { id: string; number: number; origin: string; destination: string; deliveryDate: string; state: string };
type Search = { clientRequestId: string; origin: string; destination: string; pickupDate: string;
  deliveryDate: string; weightKg: number; volumeM3: number; description: string; clientReference: string };
const labels: Record<string, string> = { published: "Publicada", withdrawn: "Retirada", used: "Utilizada", expired: "Vencida" };
const eligible = new Set(["service_confirmed", "pickup_scheduled", "unit_assigned", "cargo_picked_up", "in_transit", "at_destination", "delivered"]);
const dateText = (date: string) => new Date(date + "T00:00:00Z").toLocaleDateString("es-PE", { timeZone: "UTC" });
const formatCode = (number: number) => "TF-" + String(number).padStart(6, "0");

async function read(path: string, signal: AbortSignal) {
  const response = await fetch("/api/quotes/" + path, { cache: "no-store", signal });
  if (!response.ok) throw new Error("No se pudieron consultar los datos.");
  return response.json();
}

async function post(resource: string, payload: object) {
  const response = await fetch("/api/quotes/" + resource, {
    method: "POST", headers: { "Content-Type": "application/json", "X-TF-Request": "portal" }, body: JSON.stringify(payload),
  });
  if (!response.ok) {
    const result = await response.json().catch(() => null);
    throw new Error(result?.message ?? (response.status === 429 ? "Espera un momento antes de reintentar." : "No se pudo completar la acción."));
  }
  return response;
}

function Controls({ page, next, navigate }: { page: number; next: boolean; navigate: (value: number) => void }) {
  return <div className="fleetPagination">
    <button type="button" disabled={page === 1} onClick={() => navigate(page - 1)}>Anterior</button>
    <span>Página {page}</span>
    <button type="button" disabled={!next} onClick={() => navigate(page + 1)}>Siguiente</button>
  </div>;
}

function SpotList({ items, children }: { items: Opportunity[]; children: (item: Opportunity) => React.ReactNode }) {
  return <ul className="orderRecordList">{items.map(item => <li key={item.id}>
    <div className="orderRecordHeading">
      <strong>{item.origin} → {item.destination}</strong>
      {item.state && <span className="orderRecordState">{labels[item.state] ?? item.state}</span>}
    </div>
    <p>Disponible del {dateText(item.availableFrom)} al {dateText(item.availableUntil)}</p>
    <p>Hasta {item.maxWeightKg} kg y {item.maxVolumeM3} m³. Vigente hasta el {dateText(item.expiresOn)}.</p>
    {item.orderNumber && <p>Viaje base {formatCode(item.orderNumber)}</p>}
    {children(item)}
  </li>)}</ul>;
}

function Customer() {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [draft, setDraft] = useState<Search | null>(null);
  const [results, setResults] = useState<Opportunity[]>([]);
  const [selected, setSelected] = useState<string | null>(null);
  const [error, setError] = useState("");
  const heading = useId();

  async function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const form = new FormData(event.currentTarget);
    const fields = {
      clientRequestId: createRequestId(), origin: String(form.get("origin")), destination: String(form.get("destination")),
      pickupDate: String(form.get("pickup")), deliveryDate: String(form.get("delivery")), weightKg: Number(form.get("weight")),
      volumeM3: Number(form.get("volume")), description: String(form.get("description")), clientReference: String(form.get("reference")),
    };
    setBusy(true); setError(""); setDraft(null); setSelected(null);
    try {
      const response = await post("spot-search", fields);
      setResults((await response.json()).items); setDraft(fields);
    } catch (reason) { setError((reason as Error).message); }
    finally { setBusy(false); }
  }

  async function request(id: string) {
    if (!draft || busy) return;
    setBusy(true); setError("");
    try {
      await post("spot", { opportunityId: id, details: draft });
      router.push("/clientes/cotizaciones/solicitudes");
    } catch (reason) { setError((reason as Error).message); setBusy(false); }
  }

  return <>
    <section className="appPanel" aria-labelledby={heading}>
      <form className="fleetForm quoteForm" onSubmit={search} onChange={() => { setDraft(null); setSelected(null); setError(""); }}>
        <h2 id={heading} className="quoteWide">Buscar un viaje de retorno</h2>
        <label>Origen<input name="origin" required minLength={2} maxLength={100} disabled={busy} /></label>
        <label>Destino<input name="destination" required minLength={2} maxLength={100} disabled={busy} /></label>
        <label>Fecha de recojo<input name="pickup" type="date" required disabled={busy} /></label>
        <label>Fecha de entrega<input name="delivery" type="date" required disabled={busy} /></label>
        <label>Peso (kg)<input name="weight" type="number" min=".01" max="100000" step=".01" required disabled={busy} /></label>
        <label>Volumen (m³)<input name="volume" type="number" min=".001" max="1000" step=".001" required disabled={busy} /></label>
        <label>Referencia<input name="reference" maxLength={100} disabled={busy} /></label>
        <label className="quoteWide">Descripción de la carga<textarea name="description" rows={2} maxLength={500} disabled={busy} /></label>
        <div className="quoteFormActions"><button disabled={busy}>{busy ? "Procesando…" : "Buscar oportunidades"}</button></div>
      </form>
    </section>
    {error && <p className="loginError" role="alert">{error}</p>}
    {draft && <section className="appPanel fleetTable" aria-live="polite">
      <h2>Resultados</h2>
      {results.length === 0 ? <p>No hay coincidencias. Prueba otras fechas o <Link href="/clientes/cotizaciones/estandar">solicita una cotización estándar</Link>.</p> :
        <SpotList items={results}>{item => <div className="orderRecordActions">
          {selected === item.id ? <>
            <p>Operaciones confirmará el precio y la disponibilidad.</p>
            <button type="button" className="fleetConfirmPrimary" onClick={() => void request(item.id)} disabled={busy}>Confirmar solicitud</button>
            <button type="button" className="fleetAction" onClick={() => setSelected(null)} disabled={busy}>Volver</button>
          </> : <button type="button" className="fleetAction" onClick={() => setSelected(item.id)} disabled={busy}>Solicitar cotización</button>}
        </div>}</SpotList>}
    </section>}
  </>;
}

function Operations() {
  const [page, setPage] = useState(1);
  const [orderPage, setOrderPage] = useState(1);
  const [data, setData] = useState<{ items: Opportunity[]; hasMore: boolean } | null>(null);
  const [orderData, setOrderData] = useState<{ items: Order[]; hasMore: boolean } | null>(null);
  const [refresh, setRefresh] = useState(0);
  const [busy, setBusy] = useState(false);
  const [selected, setSelected] = useState("");
  const [confirm, setConfirm] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [loadError, setLoadError] = useState("");
  const [notice, setNotice] = useState("");
  const source = orderData?.items.find(order => order.id === selected);
  const orders = orderData?.items.filter(order => eligible.has(order.state)) ?? [];

  useEffect(() => {
    const controller = new AbortController();
    read("spot-opportunities?page=" + page, controller.signal).then(setData)
      .catch(() => { if (!controller.signal.aborted) setLoadError("No se pudo consultar las oportunidades."); });
    return () => controller.abort();
  }, [page, refresh]);
  useEffect(() => {
    const controller = new AbortController();
    read("orders?page=" + orderPage, controller.signal).then(setOrderData)
      .catch(() => { if (!controller.signal.aborted) setLoadError("No se pudo consultar los pedidos."); });
    return () => controller.abort();
  }, [orderPage, refresh]);

  async function publish(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || !source) return;
    const form = event.currentTarget;
    const values = new FormData(form);
    setBusy(true); setError(""); setNotice("");
    try {
      await post("spot-publish", { sourceOrderId: source.id, destination: values.get("destination"),
        availableFrom: values.get("from"), availableUntil: values.get("until"), expiresOn: values.get("expires"),
        maxWeightKg: Number(values.get("weight")), maxVolumeM3: Number(values.get("volume")) });
      form.reset(); setSelected(""); setPage(1); setRefresh(value => value + 1); setNotice("Oportunidad publicada.");
    } catch (reason) { setError((reason as Error).message); }
    finally { setBusy(false); }
  }

  async function withdraw(id: string) {
    setBusy(true); setError(""); setNotice("");
    try {
      await post("spot-withdraw", { id });
      setConfirm(null); setRefresh(value => value + 1); setNotice("Oportunidad retirada.");
    } catch (reason) { setError((reason as Error).message); }
    finally { setBusy(false); }
  }

  return <>
    <section className="appPanel">
      <form className="fleetForm quoteForm" onSubmit={publish}>
        <h2 className="quoteWide">Publicar viaje de retorno</h2>
        <label className="quoteWide">Pedido base<select value={selected} onChange={event => setSelected(event.target.value)} required disabled={!orders.length || busy}>
          <option value="">{orderData ? "Seleccionar pedido base" : "Consultando pedidos…"}</option>
          {orders.map(order => <option key={order.id} value={order.id}>{formatCode(order.number)} · {order.origin} → {order.destination}</option>)}
        </select></label>
        {orderData && <Controls page={orderPage} next={orderData.hasMore && !busy} navigate={value => {
          if (busy) return;
          setOrderData(null); setSelected(""); setOrderPage(value);
        }} />}
        {source && <p className="quoteWide">El retorno parte de {source.destination}. La entrega del viaje base está prevista para el {dateText(source.deliveryDate)}.</p>}
        <label>Destino del retorno<input name="destination" required minLength={2} maxLength={100} disabled={busy} /></label>
        <label>Disponible desde<input name="from" type="date" required disabled={busy} /></label>
        <label>Disponible hasta<input name="until" type="date" required disabled={busy} /></label>
        <label>Fecha de vencimiento<input name="expires" type="date" required disabled={busy} /></label>
        <label>Peso máximo (kg)<input name="weight" type="number" min=".01" max="100000" step=".01" required disabled={busy} /></label>
        <label>Volumen máximo (m³)<input name="volume" type="number" min=".001" max="1000" step=".001" required disabled={busy} /></label>
        <div className="quoteFormActions"><button disabled={busy || !source}>Publicar oportunidad</button></div>
      </form>
    </section>
    {notice && <p className="fleetNotice" role="status">{notice}</p>}
    {(error || loadError) && <p className="loginError" role="alert">{error || loadError}</p>}
    <section className="appPanel fleetTable">
      <h2>Oportunidades registradas</h2>
      {data ? <>
        {data.items.length ? <SpotList items={data.items}>{item => item.state === "published" &&
          <div className="orderRecordActions">
            {confirm === item.id ? <>
              <button type="button" className="fleetConfirmPrimary" onClick={() => void withdraw(item.id)} disabled={busy}>Confirmar retiro</button>
              <button type="button" className="fleetAction" onClick={() => setConfirm(null)} disabled={busy}>Volver</button>
            </> : <button type="button" className="fleetAction" onClick={() => setConfirm(item.id)} disabled={busy}>Retirar oportunidad</button>}
          </div>}</SpotList> : <p>No hay oportunidades registradas.</p>}
        <Controls page={page} next={data.hasMore && !busy} navigate={value => {
          if (busy) return;
          setData(null); setConfirm(null); setPage(value);
        }} />
      </> : !loadError && <p role="status">Consultando oportunidades…</p>}
    </section>
  </>;
}

export default function SpotWorkspace({ operations }: { operations: boolean }) {
  return operations ? <Operations /> : <Customer />;
}

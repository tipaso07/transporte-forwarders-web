"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { createRequestId } from "../../../../lib/request-id";
import { cargoDescription, cargoTotals, maxCargoLines, maxDescriptionLength, newCargoLine, type CargoLine } from "./cargo";
import { CargoFields, CargoServices } from "./cargo-fields";

type Route = { origin: string; destination: string };
type Option = { tariffId: string; model: string; maxWeightKg: number; maxVolumeM3: number; amount: number; currency: string; validUntil: string; conditions: string };
type Draft = {
  clientRequestId: string; origin: string; destination: string; pickupDate: string; deliveryDate: string;
  weightKg: number; volumeM3: number; description: string; clientReference: string; requiresManualReview: boolean;
};
const headers = { "Content-Type": "application/json", "X-TF-Request": "portal" };
const amount = new Intl.NumberFormat("es-PE", { maximumFractionDigits: 3 });
const dateText = new Intl.DateTimeFormat("es-PE", { dateStyle: "short", timeZone: "UTC" });

export default function QuoteEstimator({ canRequest }: { canRequest: boolean }) {
  const router = useRouter();
  const [routes, setRoutes] = useState<Route[]>([]);
  const [routeError, setRouteError] = useState(false);
  const [origin, setOrigin] = useState("");
  const [pickup, setPickup] = useState("");
  const [lines, setLines] = useState([newCargoLine(0)]);
  const nextLine = useRef(1);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [results, setResults] = useState<Option[] | null>(null);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [pending, setPending] = useState<Option | "manual" | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    fetch("/api/quotes/routes", { cache: "no-store", signal: controller.signal }).then(response => {
      if (!response.ok) throw new Error();
      return response.json();
    }).then(setRoutes).catch(() => { if (!controller.signal.aborted) setRouteError(true); });
    return () => controller.abort();
  }, []);

  function invalidate() {
    setResults(null);
    setDraft(null);
    setPending(null);
    setError("");
  }

  function changeLine(id: number, patch: Partial<CargoLine>) {
    setLines(previous => previous.map(line => line.id === id ? { ...line, ...patch } : line));
    invalidate();
  }

  function addLine() {
    const row = newCargoLine(nextLine.current++);
    setLines(previous => previous.length < maxCargoLines ? [...previous, row] : previous);
    invalidate();
  }

  function removeLine(id: number) {
    setLines(previous => previous.length > 1 ? previous.filter(line => line.id !== id) : previous);
    invalidate();
  }

  async function estimate(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    invalidate();
    const form = new FormData(event.currentTarget);
    const originName = String(form.get("origin")).trim().replace(/\s+/g, " ");
    const destinationName = String(form.get("destination")).trim().replace(/\s+/g, " ");
    if (originName.length < 2 || destinationName.length < 2 || originName.toUpperCase() === destinationName.toUpperCase()) {
      setError("Ingresa un origen y un destino distintos.");
      return;
    }
    const pickupDate = String(form.get("pickup"));
    const deliveryDate = String(form.get("delivery"));
    const limaNow = Date.now() - 5 * 60 * 60 * 1000;
    const today = new Date(limaNow).toISOString().slice(0, 10);
    const limit = new Date(limaNow + 90 * 86400000).toISOString().slice(0, 10);
    if (pickupDate < today || deliveryDate < pickupDate || deliveryDate > limit) {
      setError("Elige un recojo desde hoy y una entrega dentro de los próximos 90 días.");
      return;
    }
    const totals = cargoTotals(lines);
    if (!totals || totals.weight < 0.01 || totals.weight > 100000 || totals.volume < 0.001 ||
        totals.volume > 1000 || lines.some(line => !line.goods.trim())) {
      setError("Revisa la mercancía, la cantidad, el peso y el volumen de cada grupo.");
      return;
    }
    const description = cargoDescription(lines, form);
    if (description.length > maxDescriptionLength) {
      setError("El detalle supera los 500 caracteres. Acorta los nombres de mercancía o las observaciones.");
      return;
    }

    setBusy(true);
    try {
      const payload: Draft = {
        clientRequestId: createRequestId(), origin: originName, destination: destinationName,
        pickupDate, deliveryDate, weightKg: totals.weight,
        volumeM3: totals.volume, description, clientReference: String(form.get("reference")),
        requiresManualReview: form.has("originServices") || form.has("destinationServices"),
      };
      const response = await fetch("/api/quotes/estimate", { method: "POST", headers, body: JSON.stringify(payload) });
      const value = await response.json().catch(() => null);
      if (!response.ok || !Array.isArray(value?.items)) {
        setError(value?.message ?? "No se pudieron consultar las tarifas.");
        return;
      }
      setDraft(payload);
      setResults(value.items);
    } catch {
      setError("No se pudo consultar la tarifa. Revisa tu conexión e inténtalo nuevamente.");
    } finally {
      setBusy(false);
    }
  }

  async function request() {
    if (!draft || !pending || busy) return;
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/quotes/requests", {
        method: "POST", headers, body: JSON.stringify({ ...draft, tariffId: pending === "manual" ? null : pending.tariffId }),
      });
      if (!response.ok) {
        setError((await response.json().catch(() => null))?.message ?? "No se pudo registrar la solicitud.");
        return;
      }
      router.push("/clientes/cotizaciones/solicitudes");
      invalidate();
    } catch {
      setError("No se pudo conectar con el servidor. Puedes reintentar la misma solicitud.");
    } finally {
      setBusy(false);
    }
  }

  const origins = [...new Set(routes.map(route => route.origin))];
  const destinations = [...new Set(routes.filter(route => !origin || route.origin === origin.trim().toUpperCase()).map(route => route.destination))];
  const totals = cargoTotals(lines);

  return <>
    <section className="appPanel quoteWorkspace">
      <form className="fleetForm quoteCalculator" onSubmit={estimate} onChange={invalidate} onReset={() => {
        setOrigin(""); setPickup(""); setLines([newCargoLine(nextLine.current++)]); invalidate();
      }}>
        <fieldset className="quoteCalculatorSection" disabled={busy}>
          <h2>Ruta y fechas</h2>
          <div className="quoteRouteGrid">
            <label>Origen<input name="origin" list="quote-origins" value={origin} onChange={event => setOrigin(event.target.value)}
              required minLength={2} maxLength={100} autoComplete="off" /></label>
            <datalist id="quote-origins">{origins.map(value => <option key={value} value={value} />)}</datalist>
            <label>Destino<input name="destination" list="quote-destinations" required minLength={2} maxLength={100} autoComplete="off" /></label>
            <datalist id="quote-destinations">{destinations.map(value => <option key={value} value={value} />)}</datalist>
            <label>Fecha de recojo<input name="pickup" type="date" value={pickup} onChange={event => setPickup(event.target.value)} required /></label>
            <label>Fecha de entrega<input name="delivery" type="date" min={pickup || undefined} required /></label>
          </div>
          {routeError && <p role="status" className="fieldHint">Las sugerencias de ruta no están disponibles. Puedes escribir el origen y destino.</p>}
        </fieldset>

        <fieldset className="quoteCalculatorSection" disabled={busy}>
          <div className="panelHeading"><h2>Información de la carga</h2>
            <button type="button" className="quoteClear" disabled={lines.length >= maxCargoLines} onClick={addLine}>Añadir grupo de bultos</button>
          </div>
          <div className="cargoLines">{lines.map((line, index) => <CargoFields key={line.id} line={line} index={index}
            removable={lines.length > 1} change={changeLine} remove={removeLine} />)}</div>
          <dl className="quoteTotals" aria-label="Totales de la carga" aria-live="polite">
            <div><dt>Bultos</dt><dd>{totals ? amount.format(totals.quantity) : "—"}</dd></div>
            <div><dt>Peso total</dt><dd>{totals ? amount.format(totals.weight) + " kg" : "—"}</dd></div>
            <div><dt>Volumen total</dt><dd>{totals ? amount.format(totals.volume) + " m³" : "—"}</dd></div>
          </dl>
        </fieldset>

        <fieldset className="quoteCalculatorSection quoteAdditional" disabled={busy}>
          <CargoServices />
          <div className="quoteNotesGrid">
            <label><span>Referencia del cliente <small>(opcional)</small></span><input name="reference" maxLength={100} /></label>
            <label><span>Observaciones <small>(opcional)</small></span><textarea name="description" rows={2} maxLength={180} /></label>
          </div>
        </fieldset>
        {error && results === null && <p role="alert" className="loginError">{error}</p>}
        <div className="quoteFormActions">
          <button type="reset" className="quoteClear" disabled={busy}>Limpiar</button>
          <button type="submit" disabled={busy}>{busy ? "Procesando…" : "Consultar tarifas"}</button>
        </div>
      </form>
    </section>
    {error && results !== null && <p role="alert" className="loginError">{error}</p>}
    {results !== null && <section className="appPanel fleetTable" aria-live="polite">
      <h2>Alternativas de transporte</h2>
      {results.length === 0 ? <p>{draft?.requiresManualReview
        ? "Operaciones debe confirmar la tarifa de los servicios adicionales."
        : "No hay una tarifa y una unidad compatibles para estas fechas y carga."}</p> : <>
        <p className="fieldHint">Tarifas referenciales sujetas a confirmación comercial.</p>
        <div className="tableScroll"><table className="portalTable">
          <thead><tr><th>Modelo</th><th>Capacidad (kg)</th><th>Volumen (m³)</th><th>Tarifa</th>
            <th>Vigencia</th><th>Condiciones</th>{canRequest && <th>Acción</th>}</tr></thead>
          <tbody>{results.map(option => <tr key={option.tariffId}>
            <td>{option.model}</td><td>{option.maxWeightKg}</td><td>{option.maxVolumeM3}</td>
            <td>{new Intl.NumberFormat("es-PE", { style: "currency", currency: option.currency }).format(option.amount)}</td>
            <td>{dateText.format(new Date(option.validUntil + "T00:00:00Z"))}</td>
            <td className="quoteConditions">{option.conditions}</td>
            {canRequest && <td><button type="button" className="fleetAction" disabled={busy} onClick={() => setPending(option)}>Solicitar</button></td>}
          </tr>)}</tbody>
        </table></div>
      </>}
      {canRequest && <div className="quoteFormActions">
        <button type="button" className="fleetAction" disabled={busy} onClick={() => setPending("manual")}>Solicitar revisión comercial</button>
      </div>}
      {pending && <div className="fleetConfirm">
        <div><strong>{pending === "manual" ? "Solicitar revisión comercial" : `Solicitar cotización · ${pending.model}`}</strong>
          <p>Operaciones recibirá la solicitud para confirmar las condiciones del transporte.</p></div>
        <div className="fleetConfirmActions">
          <button type="button" className="fleetAction" disabled={busy} onClick={() => setPending(null)}>Cancelar</button>
          <button type="button" className="fleetConfirmPrimary" disabled={busy} onClick={request}>{busy ? "Guardando…" : "Confirmar solicitud"}</button>
        </div>
      </div>}
    </section>}
  </>;
}

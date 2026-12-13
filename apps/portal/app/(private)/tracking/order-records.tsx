"use client";

import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { createRequestId } from "../../../lib/request-id";

const changeFields = [
  { key: "clientReference", label: "Referencia del cliente", max: 100 },
  { key: "pickupAddress", label: "Dirección de recojo", max: 300 },
  { key: "deliveryAddress", label: "Dirección de entrega", max: 300 },
] as const;
const changeStates: Record<string, string> = {
  pending: "Pendiente de revisión", needs_info: "Falta información",
  approved: "Aprobada", rejected: "Rechazada", withdrawn: "Retirada",
};
const eventLabels: Record<string, string> = {
  created: "Solicitud del cliente", approve: "Operaciones aprobó", reject: "Operaciones rechazó",
  ask: "Operaciones pidió información", reply: "Respuesta del cliente", withdraw: "Cliente retiró la solicitud",
};
const actions: Record<string, string> = {
  approve: "Aprobar y aplicar", reject: "Rechazar", ask: "Pedir información", reply: "Responder", withdraw: "Retirar solicitud",
};
const categories: Record<string, string> = { guide: "Guía de remisión", proof: "Cargo firmado", photo: "Foto", receipt: "Comprobante" };
const docStates: Record<string, string> = {
  uploading: "Carga en curso o interrumpida", quarantined: "Pendiente de revisión", available: "Disponible",
  rejected: "Rechazado", archived: "Archivado", failed: "Carga fallida",
};
const date = new Intl.DateTimeFormat("es-PE", { dateStyle: "medium", timeStyle: "short", timeZone: "America/Lima" });

type Change = {
  id: string; field: string; proposedValue: string; state: string; version: number;
  events: { version: number; action: string; message: string; at: string }[];
};
type Document = {
  id: string; fileName: string; category: string; visibility: string; state: string;
  sizeBytes: number; version: number; createdAt: string;
};

function route(orderId: string, resource: string) {
  return "/api/order-records/" + resource + "?orderId=" + encodeURIComponent(orderId);
}

async function send(orderId: string, resource: string, body: Record<string, unknown> | FormData) {
  const multipart = body instanceof FormData;
  const response = await fetch(route(orderId, resource), {
    method: "POST", headers: multipart ? { "X-TF-Request": "portal" }
      : { "X-TF-Request": "portal", "Content-Type": "application/json" },
    body: multipart ? body : JSON.stringify(body),
    cache: "no-store",
  });
  if (!response.ok) {
    const data = await response.json().catch(() => null);
    const fallback = response.status === 413 ? "El archivo supera los 4 MB." :
      response.status === 429 ? "Demasiados intentos. Espera un momento." : "No se pudo completar la acción.";
    throw new Error(data?.message ?? fallback);
  }
  return response;
}

function useRecords<T>(orderId: string, resource: string) {
  const [items, setItems] = useState<T[]>([]);
  const [page, setPage] = useState(1);
  const [hasMore, setHasMore] = useState(false);
  const [loading, setLoading] = useState(true);
  const [enabled, setEnabled] = useState(false);
  const [error, setError] = useState("");
  const load = useCallback(async (signal?: AbortSignal) => {
    try {
      const response = await fetch(route(orderId, resource) + "&page=" + page, { cache: "no-store", signal });
      if (!response.ok) throw new Error();
      const data = await response.json();
      if (signal?.aborted) return;
      setItems(data.items);
      setHasMore(data.hasMore);
      setEnabled(data.enabled === true);
      setError("");
    } catch {
      if (!signal?.aborted) setError("No se pudo consultar el listado.");
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, [orderId, page, resource]);
  useEffect(() => {
    const controller = new AbortController();
    queueMicrotask(() => { if (!controller.signal.aborted) void load(controller.signal); });
    return () => controller.abort();
  }, [load]);
  return { items, hasMore, page, setPage, loading, setLoading, enabled, load, error };
}

function useRecordAction() {
  const active = useRef(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  async function run(action: () => Promise<void>) {
    if (active.current) return;
    active.current = true;
    setBusy(true);
    setError("");
    setNotice("");
    try { await action(); }
    catch (problem) { setError(problem instanceof Error ? problem.message : "No se pudo completar la acción."); }
    finally {
      active.current = false;
      setBusy(false);
    }
  }
  return { busy, error, notice, setError, setNotice, run };
}

function Paging({ page, hasMore, disabled, navigate }: {
  page: number; hasMore: boolean; disabled: boolean; navigate: (page: number) => void;
}) {
  if (page === 1 && !hasMore) return null;
  return <div className="fleetPagination">
    <button type="button" disabled={disabled || page === 1} onClick={() => navigate(page - 1)}>Anterior</button>
    <span>Página {page}</span>
    <button type="button" disabled={disabled || !hasMore} onClick={() => navigate(page + 1)}>Siguiente</button>
  </div>;
}

function Messages({ error, notice }: { error: string; notice: string }) {
  if (error) return <p role="alert" className="loginError">{error}</p>;
  if (notice) return <p role="status" className="fleetNotice">{notice}</p>;
  return null;
}

function Changes({ orderId, operations, canRequest, onChanged }: {
  orderId: string; operations: boolean; canRequest: boolean; onChanged: () => void;
}) {
  const records = useRecords<Change>(orderId, "changes");
  const work = useRecordAction();
  const attempt = useRef<{ signature: string; requestKey: string } | null>(null);
  const [creating, setCreating] = useState(false);
  const [field, setField] = useState<(typeof changeFields)[number]>(changeFields[0]);
  const [action, setAction] = useState<{ id: string; value: string } | null>(null);

  function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const draft = {
      field: field.key,
      proposedValue: String(data.get("value") ?? "").trim(),
      message: String(data.get("message") ?? "").trim(),
    };
    const signature = JSON.stringify(draft);
    void work.run(async () => {
      // Reuse the identifier if the server saved this draft but the response was lost.
      if (attempt.current?.signature !== signature) {
        attempt.current = { signature, requestKey: createRequestId() };
      }
      try {
        await send(orderId, "changes", { ...draft, requestKey: attempt.current.requestKey });
      } catch (problem) {
        if (problem instanceof TypeError) {
          throw new Error("No se pudo confirmar el envío. Reintenta con los mismos datos.");
        }
        throw problem;
      }
      attempt.current = null;
      setCreating(false);
      work.setNotice("Solicitud enviada.");
      if (records.page === 1) await records.load(); else records.setPage(1);
    });
  }

  function update(event: FormEvent<HTMLFormElement>, item: Change) {
    event.preventDefault();
    if (!action || action.id !== item.id) return;
    const message = new FormData(event.currentTarget).get("message");
    const value = action.value;
    void work.run(async () => {
      await send(orderId, "changes-action", { id: item.id, version: item.version, action: value, message });
      setAction(null);
      work.setNotice(value === "approve" ? "Cambio aplicado al pedido." : "Solicitud actualizada.");
      if (value === "approve") onChanged();
      await records.load();
    });
  }

  return <div className="orderRecordContents">
    {!operations && canRequest && !creating &&
      <button type="button" className="fleetAction" disabled={work.busy} onClick={() => setCreating(true)}>Solicitar cambio</button>}
    {creating && <form className="fleetForm orderRecordForm" onSubmit={create}>
      <label>Dato que quieres cambiar
        <select value={field.key} onChange={e => setField(changeFields.find(f => f.key === e.target.value) ?? changeFields[0])}>
          {changeFields.map(f => <option key={f.key} value={f.key}>{f.label}</option>)}
        </select>
      </label>
      <label>Dato propuesto<input name="value" maxLength={field.max} required /></label>
      <label>Motivo<textarea name="message" maxLength={600} required rows={2} /></label>
      <div className="orderRecordActions">
        <button type="submit" disabled={work.busy}>Enviar solicitud</button>
        <button type="button" className="quoteClear" disabled={work.busy} onClick={() => { setCreating(false); attempt.current = null; }}>Cancelar</button>
      </div>
    </form>}
    <Messages error={work.error || records.error} notice={work.notice} />
    {records.loading ? <p role="status">Consultando solicitudes…</p> :
      records.items.length === 0 && !records.error ? <p>No hay solicitudes para este pedido.</p> :
      <ul className="orderRecordList">{records.items.map(item => {
        const available = operations
          ? item.state === "pending" ? ["approve", "reject", "ask"] : item.state === "needs_info" ? ["reject"] : []
          : item.state === "needs_info" ? ["reply", "withdraw"] : item.state === "pending" ? ["withdraw"] : [];
        return <li key={item.id}>
          <div className="orderRecordHeading">
            <strong>{changeFields.find(f => f.key === item.field)?.label ?? item.field}</strong>
            <span className="orderRecordState" data-state={item.state}>{changeStates[item.state]}</span>
          </div>
          <p>{item.proposedValue}</p>
          <details>
            <summary>Ver conversación ({item.events.length})</summary>
            <ol className="orderRecordEvents">{item.events.map(e => <li key={e.version}>
              <strong>{eventLabels[e.action]}</strong> <time dateTime={e.at}>{date.format(new Date(e.at))}</time>
              {e.message && <p>{e.message}</p>}
            </li>)}</ol>
          </details>
          {available.length > 0 && action?.id !== item.id && <div className="orderRecordActions">
            {available.map(value => <button type="button" key={value} className="fleetAction" disabled={work.busy}
              onClick={() => setAction({ id: item.id, value })}>{actions[value]}</button>)}
          </div>}
          {action?.id === item.id && <form className="fleetForm orderRecordForm" onSubmit={e => update(e, item)}>
            {action.value === "approve" && <p>Se aplicará el dato propuesto al pedido.</p>}
            {action.value !== "withdraw" && <label>Comentario
              <textarea name="message" rows={2} required={action.value !== "approve"} maxLength={600} />
            </label>}
            <div className="orderRecordActions">
              <button type="submit" disabled={work.busy}>{actions[action.value]}</button>
              <button type="button" className="quoteClear" disabled={work.busy} onClick={() => setAction(null)}>Cancelar</button>
            </div>
          </form>}
        </li>;
      })}</ul>}
    <Paging {...records} disabled={records.loading || work.busy} navigate={page => { records.setLoading(true); setAction(null); records.setPage(page); }} />
  </div>;
}

function Documents({ orderId, operations }: { orderId: string; operations: boolean }) {
  const records = useRecords<Document>(orderId, "documents");
  const work = useRecordAction();
  const [uploading, setUploading] = useState(false);
  const [confirmation, setConfirmation] = useState<{ id: string; action: "release" | "reject" | "archive" } | null>(null);
  const labels = { release: "Publicar", reject: "Rechazar", archive: "Archivar" };

  function upload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const file = data.get("file");
    if (!(file instanceof File) || file.size === 0 || file.size > 4 * 1024 * 1024) {
      work.setError("Selecciona un archivo de hasta 4 MB.");
      return;
    }
    void work.run(async () => {
      await send(orderId, "upload", data);
      setUploading(false);
      work.setNotice("Archivo listo para revisión.");
      if (records.page === 1) await records.load(); else records.setPage(1);
    });
  }

  function download(item: Document) {
    void work.run(async () => {
      const response = await send(orderId, "download-link", { id: item.id });
      const { url } = await response.json();
      if (typeof url !== "string") throw new Error("El enlace no está disponible.");
      const downloadUrl = new URL(url, window.location.origin);
      const local = downloadUrl.origin === window.location.origin && downloadUrl.pathname === "/api/order-records/local-file";
      const r2 = downloadUrl.protocol === "https:" && /^[a-f\d]{32}\.r2\.cloudflarestorage\.com$/i.test(downloadUrl.hostname);
      if (!local && !r2) throw new Error("El enlace no está disponible.");
      const link = document.createElement("a");
      link.href = downloadUrl.href;
      link.rel = "noreferrer";
      link.click();
    });
  }

  function review(item: Document) {
    if (!confirmation || confirmation.id !== item.id) return;
    void work.run(async () => {
      await send(orderId, "documents-review", { id: item.id, version: item.version, action: confirmation.action });
      setConfirmation(null);
      work.setNotice("Documento actualizado.");
      await records.load();
    });
  }

  return <div className="orderRecordContents">
    {operations && records.enabled && !uploading && <button type="button" className="fleetAction" onClick={() => setUploading(true)}>Adjuntar documento</button>}
    {uploading && <form className="fleetForm orderRecordForm" onSubmit={upload}>
      <label>Tipo de documento<select name="category" required>
        {Object.entries(categories).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
      </select></label>
      <label>Quién puede ver el documento<select name="visibility" defaultValue="internal">
        <option value="internal">Solo Operaciones</option><option value="client">Operaciones y cliente del pedido</option>
      </select></label>
      <label>Archivo<input name="file" type="file" accept=".pdf,.jpg,.jpeg,.png" required /></label>
      <p>PDF, JPG o PNG. Máximo 4 MB.</p>
      <div className="orderRecordActions">
        <button type="submit" disabled={work.busy}>Cargar para revisión</button>
        <button type="button" className="quoteClear" disabled={work.busy} onClick={() => setUploading(false)}>Cancelar</button>
      </div>
    </form>}
    <Messages error={work.error || records.error} notice={work.notice} />
    {records.loading ? <p role="status">Consultando documentos…</p> :
      records.items.length === 0 && !records.error ? <p>{operations && !records.enabled ? "El almacenamiento de documentos aún no está configurado." : "No hay documentos disponibles para este pedido."}</p> :
      <ul className="orderRecordList">{records.items.map(item => <li key={item.id}>
        <div className="orderRecordHeading">
          <strong>{item.fileName}</strong>
          {operations && <span className="orderRecordState" data-state={item.state}>{docStates[item.state]}</span>}
        </div>
        <p>{categories[item.category]} · {Math.ceil(item.sizeBytes / 1024)} KB{operations && (item.visibility === "internal" ? " · Interno" : " · Compartido con cliente")}</p>
        <div className="orderRecordActions">
          {records.enabled && (item.state === "available" || item.state === "quarantined") &&
            <button type="button" className="fleetAction" disabled={work.busy} onClick={() => download(item)}>
              {item.state === "quarantined" ? "Descargar para revisar" : "Descargar"}
            </button>}
          {operations && confirmation?.id !== item.id && (item.state === "quarantined" ? (["release", "reject"] as const) :
            item.state === "available" ? (["archive"] as const) : []).map(action =>
            <button type="button" className="fleetAction" disabled={work.busy} key={action} onClick={() => setConfirmation({ id: item.id, action })}>{labels[action]}</button>)}
        </div>
        {confirmation?.id === item.id && <div className="orderRecordConfirm">
          <p>{confirmation.action === "release" ? "Confirma que revisaste el archivo y su visibilidad." : "Confirma que quieres retirar el archivo del listado disponible."}</p>
          <div className="orderRecordActions">
            <button type="button" className="fleetAction" disabled={work.busy} onClick={() => review(item)}>{labels[confirmation.action]}</button>
            <button type="button" className="fleetAction" disabled={work.busy} onClick={() => setConfirmation(null)}>Cancelar</button>
          </div>
        </div>}
      </li>)}</ul>}
    <Paging {...records} disabled={records.loading || work.busy} navigate={page => { records.setLoading(true); setConfirmation(null); records.setPage(page); }} />
  </div>;
}

function RecordSection({ title, children }: { title: string; children: ReactNode }) {
  const [opened, setOpened] = useState(false);
  return <details className="orderRecordSection" onToggle={e => { if (e.currentTarget.open) setOpened(true); }}>
    <summary>{title}</summary>
    {opened && children}
  </details>;
}

export default function OrderRecords(props: { orderId: string; operations: boolean; canRequest: boolean; onChanged: () => void }) {
  return <div className="orderRecords">
    <RecordSection title="Solicitudes de cambio"><Changes {...props} /></RecordSection>
    <RecordSection title="Documentos del pedido"><Documents orderId={props.orderId} operations={props.operations} /></RecordSection>
  </div>;
}

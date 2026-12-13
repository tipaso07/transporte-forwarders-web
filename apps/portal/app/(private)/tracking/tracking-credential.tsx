"use client";

import { useEffect, useRef, useState } from "react";

type Credential = { active: boolean; expiresAt: string | null; version: number };

export default function TrackingCredential({ code }: { code: string }) {
  const [open, setOpen] = useState(false);
  const [status, setStatus] = useState<Credential | null>(null);
  const [key, setKey] = useState("");
  const [confirm, setConfirm] = useState<"rotate" | "revoke" | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const view = useRef(0);
  const url = "/api/tracking-credential?code=" + encodeURIComponent(code);

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    fetch(url, { cache: "no-store", signal: controller.signal })
      .then(async response => {
        if (!response.ok) throw new Error();
        const value = await response.json() as Credential;
        if (!controller.signal.aborted) { setStatus(value); setError(""); }
      })
      .catch(() => { if (!controller.signal.aborted) setError("No se pudo consultar la clave."); });
    return () => controller.abort();
  }, [open, url]);

  async function apply() {
    if (!confirm || !status || busy) return;
    const generation = view.current;
    setBusy(true);
    setError("");
    setNotice("");
    setKey("");
    try {
      const response = await fetch(url + "&action=" + confirm + "&version=" + status.version, {
        method: "POST", headers: { "X-TF-Request": "portal" }, cache: "no-store",
      });
      if (response.status === 409) {
        const latest = await fetch(url, { cache: "no-store" });
        const value = latest.ok ? await latest.json() : null;
        if (generation !== view.current) return;
        setStatus(value);
        setConfirm(null);
        setError("La clave cambió. Revisa el estado antes de continuar.");
        return;
      }
      if (!response.ok) throw new Error();
      if (confirm === "rotate") {
        const value = await response.json();
        if (generation !== view.current) return;
        setStatus({ active: true, expiresAt: value.expiresAt, version: value.version });
        setKey(value.key);
      } else {
        if (generation !== view.current) return;
        setStatus({ active: false, expiresAt: null, version: status.version + 1 });
        setNotice("Clave revocada.");
      }
      setConfirm(null);
    } catch { if (generation === view.current) setError("No se pudo confirmar el cambio. Cierra y vuelve a abrir esta sección antes de reintentar."); }
    finally { setBusy(false); }
  }

  return <details className="orderRecordSection" onToggle={event => {
    const expanded = event.currentTarget.open;
    view.current++;
    setOpen(expanded);
    if (!expanded) { setKey(""); setStatus(null); setConfirm(null); setError(""); setNotice(""); }
  }}>
    <summary>Clave de seguimiento público</summary>
    {open && <div className="orderRecordContents">
      {status ? <>
        <p>{status.active && status.expiresAt ? "Vence el " + new Date(status.expiresAt).toLocaleDateString("es-PE", { timeZone: "America/Lima" }) : "Sin clave activa"}</p>
        <div className="orderRecordActions">
          <button type="button" className="fleetAction" disabled={busy} onClick={() => setConfirm("rotate")}>{status.active ? "Renovar clave" : "Generar clave"}</button>
          {status.active && <button type="button" className="fleetAction" disabled={busy} onClick={() => setConfirm("revoke")}>Revocar clave</button>}
        </div>
        {confirm && <div className="orderRecordConfirm">
          <p>{confirm === "revoke" ? "El cliente perderá el acceso al seguimiento con esta clave." :
            status.active ? "La clave anterior dejará de funcionar." : "Se generará una clave para este pedido."}</p>
          <div className="orderRecordActions">
            <button type="button" className="fleetConfirmPrimary" onClick={() => void apply()} disabled={busy}>Confirmar</button>
            <button type="button" className="fleetAction" onClick={() => setConfirm(null)} disabled={busy}>Cancelar</button>
          </div>
        </div>}
      </> : !error && <p role="status">Consultando la clave…</p>}
      {key && <div className="fleetForm orderRecordForm">
        <label>Clave para compartir por un canal autorizado<input value={key} readOnly autoComplete="off" spellCheck={false} /></label>
        <p>La clave se muestra una sola vez.</p>
      </div>}
      {error && <p className="loginError" role="alert">{error}</p>}
      {notice && <p className="fleetNotice" role="status">{notice}</p>}
    </div>}
  </details>;
}

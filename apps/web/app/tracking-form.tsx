"use client";

import { useEffect, useId, useRef, useState, type FormEvent } from "react";
import Script from "next/script";
import Link from "next/link";

declare global {
  interface Window {
    turnstile?: {
      render: (element: HTMLElement, options: Record<string, unknown>) => string;
      reset: (id: string) => void;
      remove: (id: string) => void;
    };
  }
}

type Tracking = { code: string; state: string; scheduledPickup: string; scheduledDelivery: string;
  milestones: { state: string; date: string }[] };
const states: Record<string, string> = {
  pending_pickup: "Pendiente de recojo", cargo_picked_up: "Recogido", in_transit: "En camino",
  delivered: "Entregado", cancelled: "Cancelado",
};
const dateText = (date: string) => new Date(date + "T00:00:00Z").toLocaleDateString("es-PE", {
  timeZone: "UTC", day: "numeric", month: "short", year: "numeric",
});

export default function TrackingForm({ siteKey }: { siteKey?: string }) {
  const codeId = useId();
  const passwordId = useId();
  const [code, setCode] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [errors, setErrors] = useState<{ code?: string; password?: string }>({});
  const [message, setMessage] = useState("");
  const [result, setResult] = useState<Tracking | null>(null);
  const [busy, setBusy] = useState(false);
  const [ready, setReady] = useState(false);
  const [token, setToken] = useState("");
  const mount = useRef<HTMLDivElement>(null);
  const widget = useRef<string | null>(null);

  useEffect(() => {
    if (!siteKey || !ready || !mount.current || !window.turnstile) return;
    const api = window.turnstile;
    const id = api.render(mount.current, {
      sitekey: siteKey, action: "public-tracking", size: "flexible",
      callback: (value: string) => { setToken(value); setMessage(""); },
      "expired-callback": () => setToken(""),
      "error-callback": () => { setToken(""); setMessage("No se pudo iniciar la verificación."); },
    });
    widget.current = id;
    return () => { api.remove(id); widget.current = null; };
  }, [siteKey, ready]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy) return;
    const normalizedCode = code.trim().toUpperCase();
    const key = password.trim();
    const nextErrors = {
      code: /^TF-\d{6,19}$/.test(normalizedCode) ? undefined : "Ingresa un código como TF-000123.",
      password: key ? undefined : "Ingresa la clave de seguimiento.",
    };
    setErrors(nextErrors);
    setResult(null);
    setMessage("");
    if (nextErrors.code || nextErrors.password || (siteKey && !token)) return;
    setBusy(true);
    setShowPassword(false);
    try {
      const response = await fetch("/api/tracking", {
        method: "POST", credentials: "omit", cache: "no-store",
        headers: { "Content-Type": "application/json", "X-TF-Request": "tracking" },
        body: JSON.stringify({ code: normalizedCode, key, turnstileToken: token || null }),
      });
      const data = await response.json().catch(() => null);
      if (!response.ok) { setMessage(data?.message ?? "No se pudo consultar el pedido. Inténtalo nuevamente."); return; }
      setResult(data);
      setPassword("");
    } catch { setMessage("No se pudo conectar con el servicio."); }
    finally {
      setBusy(false);
      setToken("");
      if (widget.current !== null) window.turnstile?.reset(widget.current);
    }
  }

  return (
    <>
      <form className="trackingForm" onSubmit={submit} noValidate>
        <label htmlFor={codeId}>Código de seguimiento</label>
        <input
          id={codeId}
          value={code}
          onChange={(event) => { setCode(event.target.value); setResult(null); setMessage(""); }}
          disabled={busy} maxLength={22}
          placeholder="Ej. TF-000123"
          autoComplete="off"
          aria-invalid={Boolean(errors.code)}
          aria-describedby={errors.code ? `${codeId}-error` : undefined}
        />
        {errors.code && <small className="fieldError" id={`${codeId}-error`}>{errors.code}</small>}

        <label htmlFor={passwordId}>Contraseña</label>
        <div className="passwordField">
          <input
            id={passwordId}
            type={showPassword ? "text" : "password"}
            value={password}
            onChange={(event) => { setPassword(event.target.value); setResult(null); setMessage(""); }}
            disabled={busy} maxLength={64}
            placeholder="Ingresa tu contraseña"
            autoComplete="off"
            aria-invalid={Boolean(errors.password)}
            aria-describedby={errors.password ? `${passwordId}-error` : undefined}
          />
          <button type="button" onClick={() => setShowPassword((current) => !current)} aria-label={showPassword ? "Ocultar contraseña" : "Mostrar contraseña"}>
            <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
              {showPassword ? (
                <>
                  <path d="M3 3l18 18" />
                  <path d="M10.6 10.6a2 2 0 0 0 2.8 2.8" />
                  <path d="M9.9 5.2A10.9 10.9 0 0 1 12 5c5.4 0 9.1 5.1 9.1 7 0 .7-.5 1.8-1.4 2.9" />
                  <path d="M6.2 6.2C4.2 7.7 2.9 10.2 2.9 12c0 1.9 3.7 7 9.1 7 1.4 0 2.7-.3 3.9-.9" />
                </>
              ) : (
                <>
                  <path d="M2.9 12S6.6 5 12 5s9.1 7 9.1 7-3.7 7-9.1 7-9.1-7-9.1-7Z" />
                  <circle cx="12" cy="12" r="2.8" />
                </>
              )}
            </svg>
          </button>
        </div>
        {errors.password && <small className="fieldError" id={`${passwordId}-error`}>{errors.password}</small>}

        {siteKey && <>
          <Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit"
            strategy="afterInteractive" onReady={() => setReady(true)}
            onError={() => setMessage("No se pudo cargar la verificación.")} />
          <div ref={mount} />
        </>}
        <button className="trackingSubmit" type="submit" disabled={busy || Boolean(siteKey && !token)}>
          {busy ? "Consultando…" : "Consultar pedido"}
        </button>
      </form>
      {message && <p className="fieldError" role="alert">{message}</p>}
      <div aria-live="polite">
        {result && <section className="publicTrackingResult" aria-label="Estado del pedido">
          <p>{result.code}</p>
          <h2>{states[result.state]}</h2>
          <dl><div><dt>Recojo programado</dt><dd>{dateText(result.scheduledPickup)}</dd></div>
            <div><dt>Entrega programada</dt><dd>{dateText(result.scheduledDelivery)}</dd></div></dl>
          {result.milestones.length > 0 && <ol>{result.milestones.map(item =>
            <li key={item.state}><strong>{states[item.state]}</strong><time dateTime={item.date}>{dateText(item.date)}</time></li>)}</ol>}
          <Link href="/contacto">Contactar a soporte</Link>
        </section>}
      </div>
    </>
  );
}

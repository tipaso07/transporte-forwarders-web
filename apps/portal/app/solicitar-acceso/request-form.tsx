"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import Script from "next/script";

export default function AccessRequestForm({ siteKey }: { siteKey?: string }) {
  const [country, setCountry] = useState("PE");
  const [sent, setSent] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  const [ready, setReady] = useState(false);
  const [token, setToken] = useState("");
  const mount = useRef<HTMLDivElement>(null);
  const widget = useRef<string | null>(null);

  useEffect(() => {
    if (!siteKey || sent || !ready || !mount.current || !window.turnstile) return;
    const api = window.turnstile;
    const id = api.render(mount.current, {
      sitekey: siteKey,
      action: "customer-access",
      size: "flexible",
      callback: (value: string) => { setToken(value); setError(""); },
      "expired-callback": () => setToken(""),
      "error-callback": () => { setToken(""); setError("No se pudo cargar la verificación."); },
    });
    widget.current = id;
    return () => { api.remove(id); widget.current = null; };
  }, [ready, sent, siteKey]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending || (siteKey && !token)) return;

    const fields = Object.fromEntries(new FormData(event.currentTarget));
    setPending(true);
    setError("");
    try {
      const response = await fetch("/api/auth/request-customer-access", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ ...fields, turnstileToken: token || null }),
      });
      if (response.status === 202) setSent(true);
      else if (response.status === 400) {
        const result = await response.json().catch(() => null) as { message?: string } | null;
        setError(result?.message ?? "Revisa los datos de la solicitud.");
      } else if (response.status === 429) setError("Espera un momento antes de volver a enviar.");
      else setError("El portal no pudo recibir la solicitud. Inténtalo nuevamente.");
    } catch {
      setError("No se pudo conectar con el portal.");
    } finally {
      setPending(false);
      setToken("");
      if (widget.current !== null) window.turnstile?.reset(widget.current);
    }
  }

  if (sent) return <p className="fleetNotice" role="status">Solicitud recibida. Tu acceso queda pendiente de revisión.</p>;

  return <form onSubmit={submit}>
    <fieldset disabled={pending}>
      <label htmlFor="access-company">Razón social</label>
      <input id="access-company" name="legalName" autoComplete="organization" required minLength={2} maxLength={200} />
      <div className="accessRequestFields">
        <div>
          <label htmlFor="access-country">País</label>
          <select id="access-country" name="countryCode" value={country} onChange={event => setCountry(event.target.value)}>
            <option value="PE">Perú</option><option value="BO">Bolivia</option>
          </select>
        </div>
        <div>
          <label htmlFor="access-tax">{country === "PE" ? "RUC" : "NIT"}</label>
          <input id="access-tax" name="taxId" required minLength={country === "PE" ? 11 : 5}
            maxLength={country === "PE" ? 11 : 40} pattern={country === "PE" ? "[0-9]{11}" : "[A-Za-z0-9\\-]{5,40}"}
            inputMode={country === "PE" ? "numeric" : "text"} />
        </div>
      </div>
      <label htmlFor="access-contact">Nombre y apellido del contacto</label>
      <input id="access-contact" name="contactName" autoComplete="name" required minLength={2} maxLength={160} />
      <label htmlFor="access-email">Correo de trabajo</label>
      <input id="access-email" name="email" type="email" autoComplete="email" required maxLength={254} />
      <label htmlFor="access-phone">Teléfono de contacto</label>
      <input id="access-phone" name="phone" type="tel" autoComplete="tel" required minLength={7} maxLength={32} />
    </fieldset>
    {siteKey && <>
      <Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit" strategy="afterInteractive"
        onReady={() => setReady(true)} onError={() => setError("No se pudo cargar la verificación.")} />
      <div ref={mount} className="turnstileMount" />
    </>}
    {error && <p className="loginError" role="alert">{error}</p>}
    <button type="submit" disabled={pending || Boolean(siteKey && !token)}>{pending ? "Enviando…" : "Enviar solicitud"}</button>
  </form>;
}

"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import Script from "next/script";

export default function RequestResetForm({ local, siteKey }: { local: boolean; siteKey?: string }) {
  const [sent, setSent] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");

  const [ready, setReady] = useState(false);
  const [token, setToken] = useState("");
  const mount = useRef<HTMLDivElement>(null);
  const widget = useRef<string | null>(null);

  useEffect(() => {
    if (local || sent || !ready || !siteKey || !mount.current || !window.turnstile) return;
    const api = window.turnstile;
    const id = api.render(mount.current, {
      sitekey: siteKey,
      action: "password-recovery",
      size: "flexible",
      callback: (value: string) => setToken(value),
      "expired-callback": () => setToken(""),
      "error-callback": () => { setToken(""); setError("No se pudo iniciar la verificación."); },
    });
    widget.current = id;
    return () => {
      api.remove(id);
      widget.current = null;
    };
  }, [local, sent, ready, siteKey]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending || (!local && !token)) return;
    const email = new FormData(event.currentTarget).get("email");
    setPending(true);
    setError("");
    try {
      const response = await fetch("/api/auth/forgot-password", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ email, turnstileToken: token || null }),
        cache: "no-store",
      });
      if (response.status === 202) setSent(true);
      else setError(response.status === 429 ? "Demasiadas solicitudes. Espera un momento antes de reintentar." :
        "No se pudo procesar la solicitud. Inténtalo nuevamente.");
    } catch { setError("No se pudo conectar con el portal."); }
    finally {
      setPending(false);
      setToken("");
      if (widget.current !== null) window.turnstile?.reset(widget.current);
    }
  }

  if (sent) return <div role="status">
    <p>Si el correo está registrado, recibirás un enlace para restablecer tu contraseña.</p>
    {local && <p>En esta prueba, el enlace queda en el buzón local.</p>}
  </div>;

  return <form onSubmit={submit}>
    <label htmlFor="recovery-email">Correo de tu cuenta</label>
    <input id="recovery-email" name="email" type="email" required maxLength={254} autoComplete="email" disabled={pending} />
    {!local && <>
      <Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit"
        strategy="afterInteractive" onReady={() => setReady(true)}
        onError={() => setError("No se pudo cargar la verificación.")} />
      <div ref={mount} className="turnstileMount" />
    </>}
    {error && <p className="loginError" role="alert">{error}</p>}
    <button type="submit" disabled={pending || (!local && !token)}>{pending ? "Solicitando…" : "Solicitar enlace"}</button>
  </form>;
}

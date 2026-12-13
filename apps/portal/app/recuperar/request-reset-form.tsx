"use client";

import { useState, type FormEvent } from "react";

export default function RequestResetForm() {
  const [sent, setSent] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const email = new FormData(event.currentTarget).get("email");
    setPending(true);
    setError("");
    try {
      const response = await fetch("/api/auth/forgot-password", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ email }),
        cache: "no-store",
      });
      if (response.status === 202) setSent(true);
      else setError(response.status === 429 ? "Demasiadas solicitudes. Espera un momento antes de reintentar." :
        "No se pudo procesar la solicitud. Inténtalo nuevamente.");
    } catch { setError("No se pudo conectar con el portal."); }
    finally { setPending(false); }
  }

  if (sent) return <div role="status">
    <p>Si el correo está registrado, se generará un enlace para restablecer tu contraseña.</p>
    <p>En esta prueba, el enlace queda en el buzón local.</p>
  </div>;

  return <form onSubmit={submit}>
    <label htmlFor="recovery-email">Correo de tu cuenta</label>
    <input id="recovery-email" name="email" type="email" required maxLength={254} autoComplete="email" disabled={pending} />
    {error && <p className="loginError" role="alert">{error}</p>}
    <button type="submit" disabled={pending}>{pending ? "Solicitando…" : "Solicitar enlace"}</button>
  </form>;
}

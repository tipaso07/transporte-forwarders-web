"use client";

import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import NewPasswordFields from "../activar/new-password-fields";

export default function ResetPasswordForm() {
  const [token, setToken] = useState<string | null | undefined>(undefined);
  const [pending, setPending] = useState(false);
  const [done, setDone] = useState(false);
  const [error, setError] = useState("");
  const consumedFragment = useRef(false);

  useEffect(() => {
    if (consumedFragment.current) return;
    consumedFragment.current = true;
    const value = new URLSearchParams(window.location.hash.slice(1)).get("token");
    if (window.location.hash) window.history.replaceState(null, "", window.location.pathname);
    queueMicrotask(() => setToken(value && /^[A-Za-z0-9_-]{43}$/.test(value) ? value : null));
  }, []);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!token || pending) return;
    const values = new FormData(event.currentTarget);
    const password = values.get("password");
    if (password !== values.get("confirm")) {
      setError("Las contraseñas no coinciden.");
      return;
    }
    setPending(true);
    setError("");
    try {
      const response = await fetch("/api/auth/reset-password", {
        method: "POST",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ token, password }),
        cache: "no-store",
      });
      if (response.status === 204) {
        setDone(true);
        setToken(null);
        return;
      }
      const data = await response.json().catch(() => null);
      if (data?.code === "invalid_link") setToken(null);
      setError(response.status === 429 ? "Demasiados intentos. Espera un momento." :
        data?.message ?? "No se pudo cambiar la contraseña.");
    } catch { setError("No se pudo conectar con el portal."); }
    finally { setPending(false); }
  }

  if (done) return <>
    <p role="status">Contraseña actualizada. Vuelve a iniciar sesión con la nueva contraseña.</p>
    <Link className="textAction" href="/">Iniciar sesión</Link>
  </>;
  if (token === undefined) return <p role="status">Verificando el enlace…</p>;
  if (!token) return <>
    <p role="alert">El enlace venció o ya se utilizó.</p>
    <Link className="textAction" href="/recuperar">Solicitar un enlace nuevo</Link>
  </>;

  return <>
    <form onSubmit={submit}>
      <NewPasswordFields label="Nueva contraseña" />
      {error && <p className="loginError" role="alert">{error}</p>}
      <button type="submit" disabled={pending}>{pending ? "Guardando…" : "Cambiar contraseña"}</button>
    </form>
    <Link className="textAction" href="/">Volver al inicio de sesión</Link>
  </>;
}

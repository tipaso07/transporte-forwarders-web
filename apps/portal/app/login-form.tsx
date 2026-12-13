"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import Script from "next/script";
import Link from "next/link";
import { useRouter } from "next/navigation";
import StaffVerification from "./staff-verification";

declare global {
  interface Window {
    turnstile?: {
      render: (element: HTMLElement, options: Record<string, unknown>) => string;
      reset: (id: string) => void;
      remove: (id: string) => void;
    };
  }
}

export default function LoginForm({ siteKey, allowPasswordRecovery }: { siteKey?: string; allowPasswordRecovery?: boolean }) {
  const router = useRouter();
  const [staffStep, setStaffStep] = useState<"enroll" | "verify" | null>(null);
  const [passwordVisible, setPasswordVisible] = useState(false);
  const [error, setError] = useState("");
  const [pending, setPending] = useState(false);
  const [token, setToken] = useState("");
  const [ready, setReady] = useState(false);
  const mount = useRef<HTMLDivElement>(null);
  const widget = useRef<string | null>(null);

  useEffect(() => {
    if (staffStep || !siteKey || !ready || !mount.current || !window.turnstile) return;
    const api = window.turnstile;
    widget.current = api.render(mount.current, {
      sitekey: siteKey, action: "portal-login",
      callback: (value: string) => setToken(value),
      "expired-callback": () => setToken(""),
      "error-callback": () => setToken(""),
    });
    return () => { if (widget.current) api.remove(widget.current); widget.current = null; };
  }, [siteKey, ready, staffStep]);

  async function login(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const form = new FormData(event.currentTarget);
    setPending(true); setError("");
    try {
      const r = await fetch("/api/auth/login", {
        method: "POST", credentials: "same-origin",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ email: form.get("email"), password: form.get("password"), turnstileToken: token || null }),
      });
      if (r.status === 202) {
        const data = await r.json();
        if (data.next === "enroll" || data.next === "verify") {
          setStaffStep(data.next);
          return;
        }
      } else if (r.ok) {
        const session = await r.json();
        enter(session.roles);
        return;
      }
      setError(r.status === 429 ? "Demasiados intentos. Espera un momento." : r.status === 401 ? "Usuario o contraseña incorrectos." : "No se pudo iniciar sesión. Inténtalo más tarde.");
    } catch { setError("No se pudo conectar con el servicio."); }
    finally {
      if (widget.current) window.turnstile?.reset(widget.current);
      setToken(""); setPending(false);
    }
  }

  function enter(roles: string[]) {
    router.replace(roles.includes("Driver") ? "/conductor/inicio" : "/dashboard");
    router.refresh();
  }

  async function restartLogin() {
    await fetch("/api/auth/mfa-cancel", {
      method: "POST", headers: { "X-TF-Request": "portal" }, signal: AbortSignal.timeout(3000),
    }).catch(() => null);
    setStaffStep(null);
    setPasswordVisible(false);
    setError("");
  }

  if (staffStep) return <StaffVerification initial={staffStep} onDone={enter} onBack={() => void restartLogin()} />;
  return <form onSubmit={login}>
    <label htmlFor="portal-user">Correo electrónico</label>
    <input id="portal-user" name="email" type="email" placeholder="Correo asignado" autoComplete="username" required maxLength={254} />
    <label htmlFor="portal-password">Contraseña</label>
    <div className="passwordField">
      <input id="portal-password" name="password" type={passwordVisible ? "text" : "password"} placeholder="Contraseña" autoComplete="current-password" required maxLength={256} />
      <button type="button" className="passwordToggle" onClick={() => setPasswordVisible(v => !v)} aria-label={passwordVisible ? "Ocultar contraseña" : "Mostrar contraseña"} aria-pressed={passwordVisible}>
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7"><path d="M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7-10-7-10-7Z"/><circle cx="12" cy="12" r="3"/>{passwordVisible && <path d="M3 3 21 21"/>}</svg>
      </button>
    </div>
    {allowPasswordRecovery && <Link className="textAction" href="/recuperar">Olvidé mi contraseña</Link>}
    {siteKey && <><Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit" strategy="afterInteractive" onReady={() => setReady(true)} /><div ref={mount} className="turnstileMount" /></>}
    {error && <p role="alert" className="loginError">{error}</p>}
    <button type="submit" disabled={pending || Boolean(siteKey && !token)}>{pending ? "Ingresando..." : "Ingresar"}</button>
  </form>;
}
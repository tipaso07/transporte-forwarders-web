"use client";

import { FormEvent, useId, useRef, useState } from "react";

export default function TrackingForm() {
  const codeId = useId();
  const passwordId = useId();
  const noticeTimer = useRef<number | null>(null);
  const [code, setCode] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [errors, setErrors] = useState<{ code?: string; password?: string }>({});
  const [notice, setNotice] = useState(false);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const nextErrors = {
      code: code.trim() ? undefined : "Ingresa el código de seguimiento.",
      password: password ? undefined : "Ingresa la contraseña.",
    };
    setErrors(nextErrors);

    if (nextErrors.code || nextErrors.password) return;

    setNotice(true);
    if (noticeTimer.current) window.clearTimeout(noticeTimer.current);
    noticeTimer.current = window.setTimeout(() => setNotice(false), 6000);
  }

  return (
    <>
      <form className="trackingForm" onSubmit={submit} noValidate>
        <label htmlFor={codeId}>Código de seguimiento</label>
        <input
          id={codeId}
          value={code}
          onChange={(event) => setCode(event.target.value)}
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
            onChange={(event) => setPassword(event.target.value)}
            placeholder="Ingresa tu contraseña"
            autoComplete="current-password"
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

        <button className="trackingSubmit" type="submit">Consultar pedido</button>
      </form>
      {notice && <div className="trackingToast" role="status">El seguimiento de pedidos estará disponible próximamente, cuando se habilite la extranet.</div>}
    </>
  );
}

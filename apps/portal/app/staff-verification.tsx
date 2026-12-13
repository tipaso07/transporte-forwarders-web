"use client";

import Image from "next/image";
import { useEffect, useRef, useState, type FormEvent } from "react";

type Setup = { setupKey: string; qrImage: string };
type Pending = "enroll" | "verify";
type Result = { session: { roles: string[] }; recoveryCodes: string[] | null; recoveryRemaining: number };

export default function StaffVerification({ initial, onBack, onDone }: {
  initial: Pending; onBack: () => void; onDone: (roles: string[]) => void;
}) {
  const [setup, setSetup] = useState<Setup | null>(null);
  const [recovery, setRecovery] = useState(false);
  const [result, setResult] = useState<Result | null>(null);
  const [busy, setBusy] = useState(false);
  const [expired, setExpired] = useState(false);
  const [error, setError] = useState("");
  const [copyNotice, setCopyNotice] = useState("");
  const field = useRef<HTMLInputElement>(null);
  const recoveryList = useRef<HTMLTextAreaElement>(null);
  const enrolling = initial === "enroll" && !setup;
  const codeLabel = enrolling ? "Código de activación" : recovery ? "Código de respaldo" : "Código de Microsoft Authenticator";

  useEffect(() => field.current?.focus(), [enrolling, recovery]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || expired) return;
    const form = event.currentTarget;
    const code = String(new FormData(form).get("code") ?? "").trim();
    setBusy(true);
    setError("");
    try {
      const response = await fetch("/api/auth/" + (enrolling ? "mfa-enroll" : "mfa-verify"), {
        method: "POST", cache: "no-store", credentials: "same-origin",
        headers: { "Content-Type": "application/json", "X-TF-Request": "portal" },
        body: JSON.stringify({ code, recovery }),
      });
      const data = await response.json().catch(() => null);
      if (!response.ok) {
        setExpired(Boolean(data?.expired));
        if (data?.expired) setSetup(null);
        setError(response.status === 429 ? "Demasiados intentos. Espera un momento." :
          data?.message ?? "No se pudo completar la verificación.");
        return;
      }
      form.reset();
      if (enrolling) setSetup(data);
      else if (data.recoveryCodes || recovery) { setSetup(null); setResult(data); }
      else onDone(data.session.roles);
    } catch { setError("No se pudo conectar. Intenta de nuevo."); }
    finally { setBusy(false); }
  }

  async function copyCodes() {
    const list = recoveryList.current;
    if (!list) return;

    if (window.isSecureContext && navigator.clipboard) {
      try {
        await navigator.clipboard.writeText(list.value);
        setCopyNotice("Códigos copiados.");
        return;
      } catch {
        // A browser can deny clipboard permission even on HTTPS.
      }
    }

    const trigger = document.activeElement;
    list.focus({ preventScroll: true });
    list.select();
    list.setSelectionRange(0, list.value.length);
    let copied = false;
    try {
      // Keep the copy synchronous on local HTTP while the tap grants permission.
      copied = document.execCommand("copy");
    } catch {
      // Leave the codes selected for the phone's native copy action.
    }
    if (copied && trigger instanceof HTMLElement) trigger.focus({ preventScroll: true });
    setCopyNotice(copied ? "Códigos copiados." : "Seleccioné los códigos. Usa «Copiar» en el menú de tu navegador.");
  }

  if (result) return <section className="staffVerification">
    <h1>{result.recoveryCodes ? "Guarda tus códigos de respaldo" : "Acceso verificado"}</h1>
    {result.recoveryCodes ? <>
      <p>Guárdalos en un lugar seguro. Cada código funciona una vez.</p>
      <textarea className="staffRecoveryCodes" ref={recoveryList} aria-label="Códigos de respaldo"
        value={result.recoveryCodes.join("\n")} rows={result.recoveryCodes.length} readOnly spellCheck={false} />
      <button className="staffSecondary" type="button" onClick={() => void copyCodes()}>Copiar códigos</button>
      {copyNotice && <p role="status">{copyNotice}</p>}
    </> : <p>Te quedan {result.recoveryRemaining} códigos de respaldo.</p>}
    <form onSubmit={event => { event.preventDefault(); onDone(result.session.roles); }}>
      <button type="submit">{result.recoveryCodes ? "Guardé mis códigos" : "Continuar al portal"}</button>
    </form>
  </section>;

  return <section className="staffVerification">
    <h1>{initial === "enroll" ? "Configura tu autenticador" : "Verifica tu ingreso"}</h1>
    {enrolling ? <p>Ingresa el código de activación que te entregó Sistemas.</p> : setup ? <>
      <p>Escanea el QR en Microsoft Authenticator y escribe el código de seis dígitos que aparece en la app.</p>
      <Image className="staffQr" src={setup.qrImage} width={172} height={172} alt="QR para vincular Microsoft Authenticator" unoptimized />
      <details><summary>Ingresar la clave manualmente</summary><code className="staffManualKey">{setup.setupKey}</code></details>
    </> : <p>{recovery ? "Usa uno de los códigos que guardaste al activar el autenticador." : "Abre Microsoft Authenticator e ingresa el código de seis dígitos."}</p>}
    <form onSubmit={submit}>
      <label htmlFor="staff-code">{codeLabel}</label>
      <input key={codeLabel} ref={field} id="staff-code" name="code" required disabled={busy || expired}
        maxLength={enrolling ? 24 : recovery ? 23 : 6} minLength={enrolling ? 24 : recovery ? 20 : 6}
        inputMode={enrolling || recovery ? "text" : "numeric"} autoComplete={enrolling || recovery ? "off" : "one-time-code"}
        spellCheck={false} autoCapitalize="off" />
      {error && <p className="loginError" role="alert">{error}</p>}
      <button type="submit" disabled={busy || expired}>{busy ? "Verificando…" : enrolling ? "Mostrar código QR" : "Verificar"}</button>
    </form>
    {initial === "verify" && !expired && <button type="button" className="staffSecondary" disabled={busy}
      onClick={() => { setRecovery(current => !current); setError(""); }}>
      {recovery ? "Usar el autenticador" : "Usar código de respaldo"}
    </button>}
    <button type="button" className="staffSecondary" disabled={busy} onClick={onBack}>Volver al ingreso</button>
  </section>;
}

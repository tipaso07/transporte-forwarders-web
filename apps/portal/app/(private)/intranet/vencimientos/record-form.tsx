"use client";

import { useActionState } from "react";
import { recordDocument } from "./record-action";
import type { Kind, Row } from "./types";

export default function RecordForm({ kind, subject }: { kind: Kind; subject: Row }) {
  const [state, action, pending] = useActionState(recordDocument, { message: "" });

  return <form className="fleetForm" action={action}>
    <input type="hidden" name="kind" value={kind} />
    <input type="hidden" name="subjectId" value={subject.subjectId} />
    <input type="hidden" name="currentId" value={subject.currentId ?? ""} />
    <div className="complianceFormFields">
      <label>Número del documento<input name="documentNumber" maxLength={60} required /></label>
      {kind === "license" && <label>Categoría<input name="licenseCategory" maxLength={20} required /></label>}
      <label>Fecha de vencimiento<input name="expiresOn" type="date" required /></label>
    </div>
    {state.message && <p className={state.saved ? "fleetNotice" : "loginError"} role={state.saved ? "status" : "alert"}>{state.message}</p>}
    <button type="submit" disabled={pending}>{pending ? "Guardando…" : "Guardar documento"}</button>
  </form>;
}

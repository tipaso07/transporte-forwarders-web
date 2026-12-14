"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

export type StaffAccount = {
  id: string;
  name: string;
  email: string | null;
  isActive: boolean;
  administrator: boolean;
  operations: boolean;
};

export default function StaffAccounts({ items, currentUserId }: { items: StaffAccount[]; currentUserId: string }) {
  const router = useRouter();
  const [pending, setPending] = useState<StaffAccount | null>(null);
  const [disabledIds, setDisabledIds] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  async function deactivate() {
    if (!pending || busy) return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const response = await fetch("/api/cuentas-internas/" + pending.id + "/baja", {
        method: "POST",
        headers: { "X-TF-Request": "portal" },
      });
      if (response.status === 401) {
        router.replace("/");
        return;
      }
      if (!response.ok) {
        const info = await response.json().catch(() => null);
        setError(info?.message ?? "No se pudo dar de baja la cuenta.");
        return;
      }
      setDisabledIds(previous => [...previous, pending.id]);
      setNotice("Cuenta dada de baja. Sus sesiones fueron revocadas.");
      setPending(null);
      router.refresh();
    } catch {
      setError("No se pudo confirmar la baja. Puedes volver a intentarlo.");
    } finally {
      setBusy(false);
    }
  }

  if (items.length === 0) return <p>No hay cuentas internas en esta página.</p>;

  return <>
    {notice && <p className="fleetNotice" role="status">{notice}</p>}
    {error && <p className="loginError" role="alert">{error}</p>}
    <div className="tableScroll"><table className="portalTable">
      <thead><tr><th>Nombre</th><th>Correo</th><th>Rol</th><th>Estado</th><th>Acción</th></tr></thead>
      <tbody>{items.map(account => {
        const active = account.isActive && !disabledIds.includes(account.id);
        const ownAccount = account.id === currentUserId;
        const roles = [account.administrator && "Administración", account.operations && "Operaciones"].filter(Boolean);
        return <tr key={account.id}>
          <td>{account.name}</td><td>{account.email}</td><td>{roles.join(" · ")}</td>
          <td>{active ? "Activa" : "De baja"}</td>
          <td>{ownAccount ? "Tu cuenta" : active && <button type="button" className="fleetAction fleetActionDanger"
            disabled={busy} onClick={() => { setError(""); setNotice(""); setPending(account); }}
            aria-label={"Dar de baja a " + account.name}>Dar de baja</button>}</td>
        </tr>;
      })}</tbody>
    </table></div>
    {pending && <div className="fleetConfirm" role="group" aria-label="Confirmar baja">
      <div><strong>Dar de baja a {pending.name}</strong>
        <p>{pending.email}</p>
        <p>Se revocarán las sesiones y los códigos de respaldo de esta cuenta.</p>
      </div>
      <div className="fleetConfirmActions">
        <button type="button" className="fleetAction" disabled={busy} onClick={() => setPending(null)}>Cancelar</button>
        <button type="button" className="fleetConfirmDanger" disabled={busy} onClick={deactivate}>
          {busy ? "Guardando..." : "Confirmar baja"}
        </button>
      </div>
    </div>}
  </>;
}

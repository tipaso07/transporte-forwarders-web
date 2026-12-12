"use client";
import { useCallback, useEffect, useState, type FormEvent } from "react";
type Type = { id:string; name:string };
type Tariff = { id:string; origin:string; destination:string; model:string; amount:number; currency:string; validFrom:string; validUntil:string; conditions:string; isActive:boolean };
const headers = {"Content-Type":"application/json","X-TF-Request":"portal"};
export default function TariffManager() {
  const [types,setTypes] = useState<Type[]>([]);
  const [items,setItems] = useState<Tariff[]>([]);
  const [page,setPage] = useState(1);
  const [hasMore,setHasMore] = useState(false);
  const [busy,setBusy] = useState(false);
  const [loading,setLoading] = useState(true);
  const [message,setMessage] = useState("");
  const [error,setError] = useState("");
  const [pending,setPending] = useState<Tariff|null>(null);
  const load = useCallback(async (signal?:AbortSignal) => {
    try {
      const [a,b] = await Promise.all([fetch("/api/fleet/types",{signal,cache:"no-store"}),fetch("/api/quotes/tariffs?page="+page,{signal,cache:"no-store"})]);
      if(!a.ok||!b.ok) throw new Error();
      setTypes(await a.json());
      const result = await b.json(); setItems(result.items); setHasMore(result.hasMore);
    } catch { if(!signal?.aborted)setError("No se pudieron consultar las tarifas."); }
    finally { if(!signal?.aborted)setLoading(false); }
  },[page]);
  useEffect(()=>{const c=new AbortController(); void Promise.resolve().then(()=>{if(!c.signal.aborted)return load(c.signal)}); return ()=>c.abort();},[load]);
  async function save(e:FormEvent<HTMLFormElement>) {
    e.preventDefault(); if(busy)return;
    const form=e.currentTarget,d=new FormData(form);
    setBusy(true);setError("");setMessage("");
    try {
      const r=await fetch("/api/quotes/tariffs",{method:"POST",headers,body:JSON.stringify({origin:d.get("origin"),destination:d.get("destination"),vehicleTypeId:d.get("type"),amount:Number(d.get("amount")),currency:d.get("currency"),validFrom:d.get("from"),validUntil:d.get("until"),conditions:d.get("conditions")})});
      if(!r.ok){setError((await r.json().catch(()=>null))?.message??"No se pudo registrar la tarifa.");return;}
      form.reset();setMessage("Tarifa registrada.");await load();
    }catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false);}
  }
  async function retire() {
    if(!pending||busy)return;setBusy(true);setError("");setMessage("");
    try {
      const r=await fetch("/api/quotes/tariffs-retire",{method:"POST",headers,body:JSON.stringify({id:pending.id})});
      if(!r.ok){setError("No se pudo retirar la tarifa.");return;}
      setPending(null);setMessage("Tarifa retirada.");await load();
    }catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false);}
  }
  return <>
    {message&&<p className="fleetNotice" role="status">{message}</p>}{error&&<p className="loginError" role="alert">{error}</p>}
    <section className="appPanel"><h2>Registrar tarifa</h2>
      <form className="fleetForm quoteForm" onSubmit={save}>
        <label>Origen<input name="origin" required minLength={2} maxLength={100} placeholder="Ej. Lima, Perú"/></label>
        <label>Destino<input name="destination" required minLength={2} maxLength={100} placeholder="Ej. Huancayo, Perú"/></label>
        <label>Tipo de vehículo<select name="type" required><option value="">Seleccionar modelo</option>{types.map(t=><option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
        <label>Moneda<select name="currency" required><option value="PEN">Soles (PEN)</option><option value="USD">Dólares (USD)</option></select></label>
        <label>Importe por viaje<input name="amount" type="number" min=".01" max="100000000" step=".01" required/></label>
        <label>Vigente desde<input name="from" type="date" required/></label>
        <label>Vigente hasta<input name="until" type="date" required/></label>
        <label className="quoteWide">Condiciones comerciales e impuestos<input name="conditions" required maxLength={500} placeholder="Indica qué incluye el importe y las condiciones aplicables"/></label>
        <div className="quoteFormActions"><button disabled={busy||!types.length}>{busy?"Guardando...":"Registrar tarifa"}</button></div>
      </form>
    </section>
    <section className="appPanel fleetTable"><h2>Tarifas registradas</h2>
      {loading?<p>Consultando tarifas...</p>:items.length===0?<p>No hay tarifas registradas.</p>:<div className="tableScroll"><table><thead><tr><th>Ruta</th><th>Modelo</th><th>Importe</th><th>Vigencia</th><th>Estado</th><th>Acciones</th></tr></thead><tbody>{items.map(t=><tr key={t.id}><td>{t.origin} → {t.destination}</td><td>{t.model}</td><td>{new Intl.NumberFormat("es-PE",{style:"currency",currency:t.currency}).format(t.amount)}</td><td>{t.validFrom} — {t.validUntil}</td><td>{t.isActive?"Registrada":"Retirada"}</td><td>{t.isActive&&<button type="button" className="fleetAction fleetActionDanger" disabled={busy} onClick={()=>setPending(t)}>Retirar</button>}</td></tr>)}</tbody></table></div>}
      {pending&&<div className="fleetConfirm"><div><strong>Retirar tarifa de {pending.origin} a {pending.destination}</strong><p>Dejará de aparecer en nuevas cotizaciones. Se conservará el registro.</p></div><div className="fleetConfirmActions"><button className="fleetAction" disabled={busy} onClick={()=>setPending(null)}>Cancelar</button><button className="fleetConfirmDanger" disabled={busy} onClick={retire}>Confirmar retiro</button></div></div>}
      <div className="fleetPagination"><button disabled={page===1||loading||busy} onClick={()=>{setLoading(true);setPage(p=>p-1)}}>Anterior</button><span>Página {page}</span><button disabled={!hasMore||loading||busy} onClick={()=>{setLoading(true);setPage(p=>p+1)}}>Siguiente</button></div>
    </section>
  </>;
}

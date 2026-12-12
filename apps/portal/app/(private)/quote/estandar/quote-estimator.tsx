"use client";
import { useEffect, useState, type FormEvent } from "react";
type Route = {origin:string;destination:string};
type Option = {model:string;maxWeightKg:number;maxVolumeM3:number;amount:number;currency:string;validUntil:string;conditions:string};
export default function QuoteEstimator() {
  const [routes,setRoutes] = useState<Route[]>([]);
  const [origin,setOrigin] = useState("");
  const [busy,setBusy] = useState(false);
  const [error,setError] = useState("");
  const [results,setResults] = useState<Option[]|null>(null);
  useEffect(()=>{
    const c=new AbortController();
    fetch("/api/quotes/routes",{cache:"no-store",signal:c.signal}).then(r=>{if(!r.ok)throw new Error();return r.json()}).then(setRoutes).catch(()=>{if(!c.signal.aborted)setError("No se pudieron cargar las rutas registradas.")});
    return ()=>c.abort();
  },[]);
  function invalidate(){setResults(null);setError("")}
  async function estimate(e:FormEvent<HTMLFormElement>) {
    e.preventDefault();if(busy)return;
    const d=new FormData(e.currentTarget);setBusy(true);setError("");setResults(null);
    try {
      const r=await fetch("/api/quotes/estimate",{method:"POST",headers:{"Content-Type":"application/json","X-TF-Request":"portal"},body:JSON.stringify({origin:d.get("origin"),destination:d.get("destination"),pickupDate:d.get("pickup"),deliveryDate:d.get("delivery"),weightKg:Number(d.get("weight")),volumeM3:Number(d.get("volume"))})});
      const value=await r.json().catch(()=>null);
      if(!r.ok){setError(value?.message??"No se pudo consultar la cotización.");return;}
      setResults(value.items);
    }catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false);}
  }
  const origins=[...new Set(routes.map(r=>r.origin))];
  const destinations=[...new Set(routes.filter(r=>!origin||r.origin===origin.trim().toUpperCase()).map(r=>r.destination))];
  return <>
    <section className="appPanel quoteWorkspace">
      <form className="fleetForm quoteForm" onSubmit={estimate} onChange={invalidate}>
        <h2 className="quoteWide">Ruta y fechas</h2>
        <label>Origen<input disabled={busy} name="origin" list="quote-origins" value={origin} onChange={e=>setOrigin(e.target.value)} required minLength={2} maxLength={100}/><datalist id="quote-origins">{origins.map(o=><option key={o} value={o}/>)}</datalist></label>
        <label>Destino<input disabled={busy} name="destination" list="quote-destinations" required minLength={2} maxLength={100}/><datalist id="quote-destinations">{destinations.map(o=><option key={o} value={o}/>)}</datalist></label>
        <label>Fecha de recojo<input disabled={busy} name="pickup" type="date" required/></label>
        <label>Fecha de entrega<input disabled={busy} name="delivery" type="date" required/></label>
        <h2 className="quoteWide">Información de carga</h2>
        <label>Peso total (kg)<input disabled={busy} name="weight" type="number" min=".01" max="100000" step=".01" required/></label>
        <label>Volumen total (m³)<input disabled={busy} name="volume" type="number" min=".001" max="1000" step=".001" required/></label>
        <div className="quoteFormActions"><button type="reset" className="quoteClear" disabled={busy} onClick={()=>{setOrigin("");invalidate()}}>Limpiar</button><button disabled={busy}>{busy?"Consultando...":"Consultar tarifas"}</button></div>
      </form>
      {error&&<p role="alert" className="loginError">{error}</p>}
    </section>
    {results!==null&&<section className="appPanel fleetTable" aria-live="polite"><h2>Alternativas de transporte</h2>
      {results.length===0?<p>No hay una tarifa y unidad compatibles. La operación requiere revisión comercial.</p>:<><p className="fieldHint">Importes referenciales sujetos a confirmación comercial y disponibilidad. No se ha reservado una unidad.</p><div className="tableScroll"><table><thead><tr><th>Modelo</th><th>Capacidad (kg)</th><th>Volumen (m³)</th><th>Tarifa</th><th>Vigencia</th><th>Condiciones</th></tr></thead><tbody>{results.map((option,i)=><tr key={option.model+option.currency+i}><td>{option.model}</td><td>{option.maxWeightKg}</td><td>{option.maxVolumeM3}</td><td>{new Intl.NumberFormat("es-PE",{style:"currency",currency:option.currency}).format(option.amount)}</td><td>{option.validUntil}</td><td className="quoteConditions">{option.conditions}</td></tr>)}</tbody></table></div></>}
    </section>}
  </>;
}

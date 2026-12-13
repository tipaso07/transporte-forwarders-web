"use client";
import { useEffect, useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
type Route = {origin:string;destination:string};
type Option = {tariffId:string;model:string;maxWeightKg:number;maxVolumeM3:number;amount:number;currency:string;validUntil:string;conditions:string};
type Draft = {clientRequestId:string;origin:string;destination:string;pickupDate:string;deliveryDate:string;weightKg:number;volumeM3:number;description:string;clientReference:string};
const headers={"Content-Type":"application/json","X-TF-Request":"portal"};
export default function QuoteEstimator({canRequest}:{canRequest:boolean}) {
  const router=useRouter();
  const [routes,setRoutes] = useState<Route[]>([]);
  const [origin,setOrigin] = useState("");
  const [busy,setBusy] = useState(false);
  const [error,setError] = useState("");
  const [results,setResults] = useState<Option[]|null>(null);
  const [draft,setDraft] = useState<Draft|null>(null);
  const [pending,setPending] = useState<Option|"manual"|null>(null);
  useEffect(()=>{
    const c=new AbortController();
    fetch("/api/quotes/routes",{cache:"no-store",signal:c.signal}).then(r=>{if(!r.ok)throw new Error();return r.json()}).then(setRoutes).catch(()=>{if(!c.signal.aborted)setError("No se pudieron cargar las rutas registradas.")});
    return ()=>c.abort();
  },[]);
  function invalidate(){setResults(null);setDraft(null);setPending(null);setError("")}
  async function estimate(e:FormEvent<HTMLFormElement>) {
    e.preventDefault();if(busy)return;
    const d=new FormData(e.currentTarget);
    const payload:Draft={clientRequestId:crypto.randomUUID(),origin:String(d.get("origin")),destination:String(d.get("destination")),pickupDate:String(d.get("pickup")),deliveryDate:String(d.get("delivery")),weightKg:Number(d.get("weight")),volumeM3:Number(d.get("volume")),description:String(d.get("description")),clientReference:String(d.get("reference"))};
    setBusy(true);invalidate();
    try {
      const r=await fetch("/api/quotes/estimate",{method:"POST",headers,body:JSON.stringify(payload)});
      const value=await r.json().catch(()=>null);
      if(!r.ok){setError(value?.message??"No se pudo consultar la cotización.");return;}
      setDraft(payload);setResults(value.items);
    }catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false);}
  }
  async function request(){
    if(!draft||!pending||busy)return;setBusy(true);setError("");
    try{
      const r=await fetch("/api/quotes/requests",{method:"POST",headers,body:JSON.stringify({...draft,tariffId:pending==="manual"?null:pending.tariffId})});
      if(!r.ok){setError((await r.json().catch(()=>null))?.message??"No se pudo registrar la solicitud.");return;}
      router.push("/clientes/cotizaciones/solicitudes");setPending(null);setDraft(null);setResults(null);
    }catch{setError("No se pudo conectar con el servidor. Puedes reintentar la misma solicitud.");}finally{setBusy(false);}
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
        <label>Referencia del cliente<input disabled={busy} name="reference" maxLength={100}/></label>
        <label className="quoteWide">Descripción de la carga<textarea disabled={busy} name="description" rows={2} maxLength={500}/></label>
        <div className="quoteFormActions"><button type="reset" className="quoteClear" disabled={busy} onClick={()=>{setOrigin("");invalidate()}}>Limpiar</button><button disabled={busy}>{busy?"Procesando...":"Consultar tarifas"}</button></div>
      </form>
    </section>
    {error&&<p role="alert" className="loginError">{error}</p>}
    {results!==null&&<section className="appPanel fleetTable" aria-live="polite"><h2>Alternativas de transporte</h2>
      {results.length===0?<p>No hay una tarifa y unidad compatibles. La operación requiere revisión comercial.</p>:<><p className="fieldHint">Importes referenciales sujetos a confirmación comercial. No se ha reservado una unidad.</p><div className="tableScroll"><table><thead><tr><th>Modelo</th><th>Capacidad (kg)</th><th>Volumen (m³)</th><th>Tarifa</th><th>Vigencia</th><th>Condiciones</th>{canRequest&&<th>Acción</th>}</tr></thead><tbody>{results.map(option=><tr key={option.tariffId}><td>{option.model}</td><td>{option.maxWeightKg}</td><td>{option.maxVolumeM3}</td><td>{new Intl.NumberFormat("es-PE",{style:"currency",currency:option.currency}).format(option.amount)}</td><td>{option.validUntil}</td><td className="quoteConditions">{option.conditions}</td>{canRequest&&<td><button type="button" className="fleetAction" disabled={busy} onClick={()=>setPending(option)}>Solicitar</button></td>}</tr>)}</tbody></table></div></>}
      {canRequest&&<div className="quoteFormActions"><button className="fleetAction" disabled={busy} onClick={()=>setPending("manual")}>Solicitar revisión comercial</button></div>}
      {pending&&<div className="fleetConfirm"><div><strong>{pending==="manual"?"Solicitar revisión comercial":`Solicitar cotización · ${pending.model}`}</strong><p>Se enviará la solicitud a Operaciones. No se confirma ni reserva un servicio todavía.</p></div><div className="fleetConfirmActions"><button className="fleetAction" disabled={busy} onClick={()=>setPending(null)}>Cancelar</button><button className="fleetConfirmPrimary" disabled={busy} onClick={request}>{busy?"Guardando...":"Confirmar solicitud"}</button></div></div>}
    </section>}
  </>;
}

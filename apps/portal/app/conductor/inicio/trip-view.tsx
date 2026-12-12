"use client";
import { useCallback,useEffect,useRef,useState } from "react";
import Link from "next/link";
type Trip={id:string;number:number;origin:string;destination:string;pickupDate:string;deliveryDate:string;pickupAddress:string;deliveryAddress:string;state:string;version:number};
const labels:Record<string,string>={unit_assigned:"Pendiente de recojo",cargo_picked_up:"Recogido",in_transit:"En camino",delivered:"Entregado"};
const actions:Record<string,string>={unit_assigned:"Marcar como recogido",cargo_picked_up:"Marcar en camino",in_transit:"Marcar como entregado"};
const code=(n:number)=>"TF-"+String(n).padStart(6,"0");
const date=(value:string)=>new Date(value+"T12:00:00-05:00").toLocaleDateString("es-PE",{day:"2-digit",month:"short",timeZone:"America/Lima"});
const headers={"Content-Type":"application/json","X-TF-Request":"portal"};
export default function TripView(){
 const [items,setItems]=useState<Trip[]>([]),[selected,setSelected]=useState(""),[today,setToday]=useState(""),[loading,setLoading]=useState(true),[busy,setBusy]=useState(false),[online,setOnline]=useState(true),[needsRefresh,setNeedsRefresh]=useState(false);
 const mutation=useRef(false);
 const [error,setError]=useState(""),[notice,setNotice]=useState(""),[report,setReport]=useState(false),[reason,setReason]=useState("");
 const load=useCallback(async(signal?:AbortSignal)=>{
  try{const r=await fetch("/api/drivers/trips",{cache:"no-store",signal});if(r.status===401||r.status===403){window.location.replace("/conductor/inicio");return;}if(!r.ok)throw new Error();
   const data=await r.json();setItems(data.items);setToday(data.today);setSelected(old=>data.items.some((t:Trip)=>t.id===old)?old:data.items[0]?.id??"");setNeedsRefresh(false);setError("");
  }catch{if(!signal?.aborted){setError("No se pudo consultar el viaje. Revisa tu conexión.");setNeedsRefresh(true);}}
  finally{if(!signal?.aborted)setLoading(false)}
 },[]);
 useEffect(()=>{const c=new AbortController();void Promise.resolve().then(()=>{if(!c.signal.aborted)return load(c.signal)});function refresh(){if(document.visibilityState==="visible"&&navigator.onLine&&!mutation.current)void load(c.signal)};function connection(){setOnline(navigator.onLine);if(!navigator.onLine)setNeedsRefresh(true);else refresh()};void Promise.resolve().then(()=>{if(!c.signal.aborted)setOnline(navigator.onLine)});window.addEventListener("online",connection);window.addEventListener("offline",connection);document.addEventListener("visibilitychange",refresh);return()=>{c.abort();window.removeEventListener("online",connection);window.removeEventListener("offline",connection);document.removeEventListener("visibilitychange",refresh)}},[load]);
 const trip=items.find(t=>t.id===selected);
 const state=trip?.state==="at_destination"?"in_transit":trip?.state??"";
 async function mutate(resource:"advance"|"incident"){
  if(!trip||busy||mutation.current||!online||needsRefresh)return;
  mutation.current=true;
  setBusy(true);setError("");setNotice("");
  try{const r=await fetch("/api/drivers/"+resource,{method:"POST",headers,body:JSON.stringify({id:trip.id,version:trip.version,...(resource==="incident"?{reason}:{})})});const data=await r.json().catch(()=>null);
   if(!r.ok){setError(data?.message??"No se pudo confirmar la actualización.");setNeedsRefresh(true);return;}
   setNotice(resource==="incident"?"Incidencia registrada.":data.state==="delivered"?"Entrega confirmada. Viaje finalizado.":"Estado actualizado: "+(labels[data.state]??"Actualizado"));
   setReport(false);setReason("");await load();
  }catch{setError("No se pudo confirmar el cambio. Consulta el viaje de nuevo antes de repetirlo.");setNeedsRefresh(true)}
  finally{mutation.current=false;setBusy(false)}
 }
 return <>
  {!online&&<p className="driverAlert" role="alert">Sin conexión. No se pueden registrar cambios.</p>}
  {notice&&<p className="driverSuccess" role="status">{notice}</p>}
  {error&&<p className="driverAlert" role="alert">{error}</p>}
  {needsRefresh&&online&&error&&(
   <button type="button" className="driverRetry" disabled={loading||busy} onClick={()=>{setLoading(true);void load()}}>
    {loading?"Consultando…":"Volver a consultar"}
   </button>
  )}
  {loading?<section className="driverCard"><p>Consultando tu viaje...</p></section>:!trip?<section className="driverCard driverEmpty"><h1>{needsRefresh?"No se pudo consultar tu viaje":"No tienes viajes pendientes"}</h1><p>{needsRefresh?"El viaje se consultará al recuperar la conexión.":"Tu próximo viaje aparecerá aquí cuando Operaciones lo asigne."}</p></section>:<section className="driverCard">
   {items.length>1&&<label className="driverSelect">Viaje asignado<select value={selected} disabled={busy} onChange={e=>{setSelected(e.target.value);setReport(false);setNotice("")}}>{items.map(t=><option key={t.id} value={t.id}>{code(t.number)} · {t.origin} → {t.destination}</option>)}</select></label>}
   <div className="driverTripCode">{code(trip.number)} <span>{date(trip.pickupDate)}</span></div>
   <div className="driverRoute"><div><small>Origen</small><h1>{trip.origin}</h1>{trip.pickupAddress&&<p>{trip.pickupAddress}</p>}</div><div className="driverRouteEnd"><small>Destino</small><h2>{trip.destination}</h2>{trip.deliveryAddress&&<p>{trip.deliveryAddress}</p>}</div></div>
   <p className="driverStatus">
    <span>Estado actual</span>
    <strong>{labels[state]}</strong>
   </p>
   {!report&&(trip.pickupDate>today?<p className="driverAlert">El viaje todavía no está programado para hoy.</p>:actions[state]&&<button className="driverPrimary" disabled={busy||!online||needsRefresh} onClick={()=>mutate("advance")}>{busy?"Registrando...":actions[state]}</button>)}
   <p className="driverSafety">Haz los cambios con el vehículo detenido.</p>
   <button
    type="button"
    className="driverReportToggle"
    aria-expanded={report}
    aria-controls="driver-incident"
    disabled={busy||(!report&&(!online||needsRefresh))}
    onClick={()=>{setReport(!report);if(report)setReason("")}}
   >
    {report?"Cancelar reporte":"Reportar incidencia"}
   </button>
   <form
    id="driver-incident"
    className="driverIncident"
    hidden={!report}
    onSubmit={event=>{event.preventDefault();if(reason)void mutate("incident")}}
   >
    <label>
     ¿Qué ocurrió?
     <select value={reason} onChange={event=>setReason(event.target.value)} disabled={busy||!report} required>
      <option value="">Selecciona una opción</option>
      <option>Demora en recojo o entrega</option>
      <option>Avería de unidad</option>
      <option>Problema con la carga</option>
      <option>Otro inconveniente</option>
     </select>
    </label>
    <button type="submit" className="driverReportSubmit" disabled={!report||!reason||busy||!online||needsRefresh}>
     {busy?"Enviando…":"Enviar reporte"}
    </button>
   </form>
  </section>}
  <div className="driverAccountLink"><Link href="/conductor/contrasena">Cambiar contraseña</Link></div>
 </>;
}

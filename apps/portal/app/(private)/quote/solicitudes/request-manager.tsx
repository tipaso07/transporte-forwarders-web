"use client";
import { useCallback,useEffect,useState,type FormEvent } from "react";
import { createRequestId } from "../../../../lib/request-id";
type Item={id:string;company:string;origin:string;destination:string;pickupDate:string;deliveryDate:string;weightKg:number;volumeM3:number;description:string;clientReference:string;vehicleTypeId:string|null;model:string|null;amount:number|null;currency:string|null;conditions:string;offerValidUntil:string|null;state:string;reviewNote:string;version:number;orderNumber:number|null;canAct:boolean;canEdit:boolean};
type VehicleType={id:string;name:string};
type Action="detail"|"edit"|"review"|"accept"|"convert";
const statuses:Record<string,string>={pending:"Pendiente de revisión",approved:"Oferta aprobada",accepted:"Aceptada",rejected:"Rechazada",converted:"Pedido creado"};
const headers={"Content-Type":"application/json","X-TF-Request":"portal"};
const money=(a:number|null,c:string|null)=>a!==null&&c?new Intl.NumberFormat("es-PE",{style:"currency",currency:c}).format(a):"Por definir";
const code=(n:number)=>"TF-"+String(n).padStart(6,"0");
export default function RequestManager({operations}:{operations:boolean}){
  const [items,setItems]=useState<Item[]>([]);
  const [types,setTypes]=useState<VehicleType[]>([]);
  const [page,setPage]=useState(1),[hasMore,setHasMore]=useState(false),[loading,setLoading]=useState(true),[busy,setBusy]=useState(false);
  const [error,setError]=useState(""),[notice,setNotice]=useState("");
  const [selected,setSelected]=useState<{item:Item;action:Action}|null>(null);
  const [decision,setDecision]=useState("approve");
  const load=useCallback(async(signal?:AbortSignal)=>{
    try{
      const r=await fetch("/api/quotes/requests?page="+page,{cache:"no-store",signal});
      if(!r.ok)throw new Error();const data=await r.json();setItems(data.items);setHasMore(data.hasMore);
      if(operations){const t=await fetch("/api/fleet/types",{cache:"no-store",signal});if(!t.ok)throw new Error();setTypes(await t.json());}
    }catch{if(!signal?.aborted)setError("No se pudieron consultar las solicitudes.");}
    finally{if(!signal?.aborted)setLoading(false);}
  },[page,operations]);
  useEffect(()=>{const c=new AbortController();void Promise.resolve().then(()=>{if(!c.signal.aborted)return load(c.signal)});return()=>c.abort()},[load]);
  function open(item:Item,action:Action){setSelected({item,action});setError("");setNotice("");setDecision("approve")}
  async function submit(e:FormEvent<HTMLFormElement>){
    e.preventDefault();if(!selected||busy)return;
    const {item,action}=selected,d=new FormData(e.currentTarget);let resource="",payload:Record<string,unknown>={id:item.id,version:item.version};
    if(action==="edit"){resource="requests-edit";payload={...payload,details:{clientRequestId:createRequestId(),tariffId:null,origin:d.get("origin"),destination:d.get("destination"),pickupDate:d.get("pickup"),deliveryDate:d.get("delivery"),weightKg:Number(d.get("weight")),volumeM3:Number(d.get("volume")),description:d.get("description"),clientReference:d.get("reference")}}}
    if(action==="review"){resource="requests-review";payload={...payload,decision,vehicleTypeId:decision==="approve"?d.get("type"):null,amount:decision==="approve"?Number(d.get("amount")):null,currency:d.get("currency"),conditions:d.get("conditions"),offerValidUntil:decision==="approve"?d.get("until"):null,note:d.get("note")}}
    if(action==="accept")resource="requests-accept";
    if(action==="convert")resource="requests-convert";
    if(!resource)return;
    setBusy(true);setError("");setNotice("");
    try{
      const r=await fetch("/api/quotes/"+resource,{method:"POST",headers,body:JSON.stringify(payload)});
      if(!r.ok){setError((await r.json().catch(()=>null))?.message??"No se pudo completar la acción.");return;}
      const data=await r.json().catch(()=>null);setSelected(null);setNotice(data?.code?"Pedido creado: "+data.code:"Solicitud actualizada.");await load();
    }catch{setError("No se pudo conectar con el servidor. Revisa el listado antes de reintentar.");}finally{setBusy(false);}
  }
  const q=selected?.item;
  return <>
    {notice&&<p className="fleetNotice" role="status">{notice}</p>}{error&&<p className="loginError" role="alert">{error}</p>}
    <section className="appPanel">
      <div className="panelHeading"><h2>{operations?"Solicitudes recibidas":"Mis solicitudes"}</h2><button className="fleetAction" disabled={busy||loading} onClick={()=>{setSelected(null);setLoading(true);setError("");void load()}}>Actualizar</button></div>
      {loading?<p>Consultando solicitudes...</p>:items.length===0?<p>No hay solicitudes registradas.</p>:<div className="tableScroll"><table className="portalTable"><thead><tr>{operations&&<th>Empresa</th>}<th>Ruta</th><th>Recojo</th><th>Importe</th><th>Estado</th><th>Acciones</th></tr></thead><tbody>{items.map(i=><tr key={i.id}>{operations&&<td>{i.company}</td>}<td>{i.origin} → {i.destination}</td><td>{i.pickupDate}</td><td>{money(i.amount,i.currency)}</td><td><span className={"workflowState "+i.state}>{statuses[i.state]??i.state}</span>{i.orderNumber!==null&&<small> · {code(i.orderNumber)}</small>}</td><td><div className="workflowActions"><button className="fleetAction" onClick={()=>open(i,"detail")} disabled={busy}>Ver</button>{(operations||i.canAct)&&i.canEdit&&<button className="fleetAction" disabled={busy} onClick={()=>open(i,"edit")}>Editar</button>}{operations&&i.state==="pending"&&<button className="fleetAction" disabled={busy} onClick={()=>open(i,"review")}>Revisar</button>}{!operations&&i.canAct&&i.state==="approved"&&!i.canEdit&&<button className="fleetConfirmPrimary" disabled={busy} onClick={()=>open(i,"accept")}>Aceptar oferta</button>}{operations&&i.state==="accepted"&&!i.canEdit&&<button className="fleetConfirmPrimary" disabled={busy} onClick={()=>open(i,"convert")}>Crear pedido</button>}</div></td></tr>)}</tbody></table></div>}
      <div className="fleetPagination"><button disabled={page===1||busy||loading} onClick={()=>{setSelected(null);setLoading(true);setPage(p=>p-1)}}>Anterior</button><span>Página {page}</span><button disabled={!hasMore||busy||loading} onClick={()=>{setSelected(null);setLoading(true);setPage(p=>p+1)}}>Siguiente</button></div>
    </section>
    {selected&&q&&<section className="appPanel fleetTable" aria-label="Detalle de solicitud">
      <div className="panelHeading"><h2>{q.origin} → {q.destination}</h2><button className="fleetAction" disabled={busy} onClick={()=>setSelected(null)}>Cerrar</button></div>
      <dl className="workflowDetails"><div><dt>Empresa</dt><dd>{q.company}</dd></div><div><dt>Estado</dt><dd>{statuses[q.state]}</dd></div><div><dt>Recojo / Entrega</dt><dd>{q.pickupDate} — {q.deliveryDate}</dd></div><div><dt>Carga</dt><dd>{q.weightKg} kg · {q.volumeM3} m³</dd></div><div><dt>Modelo</dt><dd>{q.model??"Por definir"}</dd></div><div><dt>Importe</dt><dd>{money(q.amount,q.currency)}</dd></div><div><dt>Validez de oferta</dt><dd>{q.offerValidUntil??"Por definir"}</dd></div><div><dt>Referencia</dt><dd>{q.clientReference||"—"}</dd></div><div><dt>Descripción</dt><dd className="quoteCargoDescription">{q.description||"—"}</dd></div><div><dt>Condiciones</dt><dd>{q.conditions||"—"}</dd></div>{q.reviewNote&&<div><dt>Observación comercial</dt><dd>{q.reviewNote}</dd></div>}</dl>
      {selected.action!=="detail"&&<form className="fleetForm quoteForm" key={q.id+selected.action} onSubmit={submit}>
        {selected.action==="edit"&&<><h2 className="quoteWide">Editar solicitud</h2><label>Origen<input name="origin" required maxLength={100} defaultValue={q.origin}/></label><label>Destino<input name="destination" required maxLength={100} defaultValue={q.destination}/></label><label>Recojo<input type="date" name="pickup" required defaultValue={q.pickupDate}/></label><label>Entrega<input type="date" name="delivery" required defaultValue={q.deliveryDate}/></label><label>Peso (kg)<input type="number" name="weight" min=".01" max="100000" step=".01" required defaultValue={q.weightKg}/></label><label>Volumen (m³)<input type="number" name="volume" min=".001" max="1000" step=".001" required defaultValue={q.volumeM3}/></label><label>Referencia<input name="reference" maxLength={100} defaultValue={q.clientReference}/></label><label className="quoteWide">Descripción<textarea name="description" maxLength={500} defaultValue={q.description}/></label><p className="quoteWide fieldHint">La edición devuelve la solicitud a revisión comercial y elimina la estimación anterior.</p></>}
        {selected.action==="review"&&<><h2 className="quoteWide">Revisión comercial</h2><label>Decisión<select value={decision} onChange={e=>setDecision(e.target.value)}><option value="approve">Aprobar oferta</option><option value="reject">Rechazar solicitud</option></select></label>{decision==="approve"&&<><label>Tipo de vehículo<select name="type" required defaultValue={q.vehicleTypeId??""}><option value="">Seleccionar</option>{types.map(t=><option value={t.id} key={t.id}>{t.name}</option>)}</select></label><label>Importe final<input type="number" name="amount" min=".01" max="100000000" step=".01" required defaultValue={q.amount??undefined}/></label><label>Moneda<select name="currency" defaultValue={q.currency??"PEN"}><option value="PEN">PEN (Soles)</option><option value="USD">USD (Dólares)</option></select></label><label>Oferta válida hasta<input name="until" type="date" required max={q.pickupDate} defaultValue={q.pickupDate}/></label><label className="quoteWide">Condiciones e impuestos<textarea name="conditions" required maxLength={500} defaultValue={q.conditions}/></label></>}<label className="quoteWide">{decision==="reject"?"Motivo del rechazo":"Observación para el cliente"}<textarea name="note" required={decision==="reject"} maxLength={500}/></label></>}
        {selected.action==="accept"&&<p className="quoteWide">Confirma la aceptación del importe aprobado de {money(q.amount,q.currency)} y sus condiciones. La reserva se realizará al crear el pedido.</p>}
        {selected.action==="convert"&&<p className="quoteWide">Se verificará la disponibilidad y se reservará una unidad compatible al crear el pedido.</p>}
        <div className="quoteFormActions"><button type="button" className="quoteClear" disabled={busy} onClick={()=>setSelected(null)}>Cancelar</button><button disabled={busy}>{busy?"Guardando...":selected.action==="edit"?"Guardar cambios":selected.action==="review"?"Confirmar revisión":selected.action==="accept"?"Confirmar aceptación":"Confirmar pedido"}</button></div>
      </form>}
    </section>}
  </>;
}

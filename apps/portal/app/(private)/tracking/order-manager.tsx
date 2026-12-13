"use client";
import { useCallback,useEffect,useState,type FormEvent } from "react";
import OrderRecords from "./order-records";
import TrackingCredential from "./tracking-credential";
import OrderProgress,{orderStates} from "./order-progress";
type Order={id:string;number:number;company:string;model:string;origin:string;destination:string;pickupDate:string;deliveryDate:string;weightKg:number;volumeM3:number;amount:number;currency:string;conditions:string;description:string;clientReference:string;purchaseOrder:string;guideReference:string;sender:string;pickupAddress:string;recipient:string;deliveryAddress:string;packagesCount:number|null;state:string;version:number;driverId:string|null;driverName:string|null};
const code=(n:number)=>"TF-"+String(n).padStart(6,"0");
const stateNames=orderStates;
const fields=[["clientReference","Referencia del cliente",100],["purchaseOrder","Orden de compra",100],["guideReference","Guía de remisión",100],["sender","Remitente",160],["pickupAddress","Dirección de recojo",300],["recipient","Destinatario",160],["deliveryAddress","Dirección de entrega",300],["description","Descripción de carga",500]] as const;
export default function OrderManager({operations}:{operations:boolean}){
  const [items,setItems]=useState<Order[]>([]);
  const [page,setPage]=useState(1),[hasMore,setHasMore]=useState(false),[loading,setLoading]=useState(true),[busy,setBusy]=useState(false);
  const [error,setError]=useState(""),[notice,setNotice]=useState("");
  const [selected,setSelected]=useState<Order|null>(null),[editing,setEditing]=useState(false);
  const load=useCallback(async(signal?:AbortSignal)=>{
    try{const r=await fetch("/api/quotes/orders?page="+page,{cache:"no-store",signal});if(!r.ok)throw new Error();const data=await r.json();setItems(data.items);setHasMore(data.hasMore);setSelected(current=>current?data.items.find((i:Order)=>i.id===current.id)??null:null);}
    catch{if(!signal?.aborted)setError("No se pudieron consultar los pedidos.");}finally{if(!signal?.aborted)setLoading(false);}
  },[page]);
  useEffect(()=>{const c=new AbortController();void Promise.resolve().then(()=>{if(!c.signal.aborted)return load(c.signal)});return()=>c.abort()},[load]);
  async function save(e:FormEvent<HTMLFormElement>){
    e.preventDefault();if(!selected||busy)return;const d=new FormData(e.currentTarget),payload:Record<string,unknown>={id:selected.id,version:selected.version};
    fields.forEach(([key])=>payload[key]=d.get(key));payload.packagesCount=d.get("packages")?Number(d.get("packages")):null;
    setBusy(true);setError("");setNotice("");
    try{
      const r=await fetch("/api/quotes/orders-edit",{method:"POST",headers:{"Content-Type":"application/json","X-TF-Request":"portal"},body:JSON.stringify(payload)});
      if(!r.ok){setError((await r.json().catch(()=>null))?.message??"No se pudo guardar el pedido.");return;}
      setSelected(null);setEditing(false);setNotice("Pedido actualizado.");await load();
    }catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false);}
  }
  return <>
    {notice&&<p className="fleetNotice" role="status">{notice}</p>}{error&&<p className="loginError" role="alert">{error}</p>}
    <section className="appPanel"><div className="panelHeading"><h2>{operations?"Pedidos registrados":"Mis pedidos"}</h2><button className="fleetAction" disabled={busy||loading} onClick={()=>{setSelected(null);setEditing(false);setLoading(true);setError("");void load()}}>Actualizar</button></div>
    {loading?<p>Consultando pedidos...</p>:items.length===0?<p>No hay pedidos registrados.</p>:<div className="tableScroll"><table className="portalTable"><thead><tr><th>Código</th>{operations&&<th>Empresa</th>}<th>Ruta</th><th>Recojo</th><th>Entrega</th><th>Estado</th><th>Acciones</th></tr></thead><tbody>{items.map(i=><tr key={i.id}><td>{code(i.number)}</td>{operations&&<td>{i.company}</td>}<td>{i.origin} → {i.destination}</td><td>{i.pickupDate}</td><td>{i.deliveryDate}</td><td><span className="workflowState pending">{stateNames[i.state]??i.state}</span></td><td><div className="workflowActions"><button className="fleetAction" disabled={busy} onClick={()=>{setSelected(i);setEditing(false);setError("")}}>Ver</button>{operations&&["request_registered","service_confirmed","pickup_scheduled","unit_assigned"].includes(i.state)&&<button className="fleetAction" disabled={busy} onClick={()=>{setSelected(i);setEditing(true);setError("")}}>Editar</button>}</div></td></tr>)}</tbody></table></div>}
    <div className="fleetPagination"><button disabled={page===1||busy||loading} onClick={()=>{setSelected(null);setLoading(true);setPage(p=>p-1)}}>Anterior</button><span>Página {page}</span><button disabled={!hasMore||busy||loading} onClick={()=>{setSelected(null);setLoading(true);setPage(p=>p+1)}}>Siguiente</button></div>
    </section>
    {selected&&<section className="appPanel fleetTable"><div className="panelHeading"><h2>{code(selected.number)} · {selected.origin} → {selected.destination}</h2><button className="fleetAction" disabled={busy} onClick={()=>{setSelected(null);setEditing(false)}}>Cerrar</button></div>
    <dl className="workflowDetails"><div><dt>Empresa</dt><dd>{selected.company}</dd></div><div><dt>Estado</dt><dd>{stateNames[selected.state]}</dd></div><div><dt>Modelo</dt><dd>{selected.model}</dd></div><div><dt>Recojo / Entrega</dt><dd>{selected.pickupDate} — {selected.deliveryDate}</dd></div><div><dt>Carga</dt><dd>{selected.weightKg} kg · {selected.volumeM3} m³</dd></div><div><dt>Importe aprobado</dt><dd>{new Intl.NumberFormat("es-PE",{style:"currency",currency:selected.currency}).format(selected.amount)}</dd></div><div><dt>Condiciones</dt><dd>{selected.conditions}</dd></div><div><dt>Bultos</dt><dd>{selected.packagesCount??"—"}</dd></div>{fields.map(([key,label])=><div key={key}><dt>{label}</dt><dd>{selected[key]||"—"}</dd></div>)}</dl>
    {editing&&<form className="fleetForm quoteForm" onSubmit={save} key={selected.id}><h2 className="quoteWide">Datos del servicio</h2>{fields.map(([key,label,max])=><label key={key}>{label}<input name={key} maxLength={max} defaultValue={selected[key]}/></label>)}<label>Bultos<input type="number" name="packages" min="1" max="1000000" step="1" defaultValue={selected.packagesCount??undefined}/></label><p className="quoteWide fieldHint">La ruta, las fechas, el importe y la reserva aprobados no cambian en esta edición.</p><div className="quoteFormActions"><button type="button" className="quoteClear" disabled={busy} onClick={()=>setEditing(false)}>Cancelar</button><button disabled={busy}>{busy?"Guardando...":"Guardar datos"}</button></div></form>}
    <OrderRecords key={selected.id} orderId={selected.id} operations={operations}
      canRequest={["request_registered","service_confirmed","pickup_scheduled","unit_assigned"].includes(selected.state)}
      onChanged={()=>{setEditing(false);void load()}}/>
    {operations&&<TrackingCredential key={"credential-" + selected.id} code={code(selected.number)}/>}
    <OrderProgress key={selected.id+selected.version} order={selected} operations={operations} onChanged={()=>{setEditing(false);setNotice("Pedido actualizado.");void load()}}/>
    </section>}
  </>;
}

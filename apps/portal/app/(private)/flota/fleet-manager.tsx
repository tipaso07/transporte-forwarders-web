"use client";
import { useCallback, useEffect, useState, type FormEvent } from "react";

type VehicleType = { id: string; name: string; maxWeightKg: number; maxVolumeM3: number };
type Vehicle = { id: string; plate: string; model: string; state: string; isActive: boolean; maxWeightKg: number; maxVolumeM3: number };
const statuses: Record<string, string> = {available:"Disponible",assigned:"Asignada",maintenance:"Mantenimiento",inactive:"Inactiva"};

export default function FleetManager() {
  const [types,setTypes] = useState<VehicleType[]>([]);
  const [vehicles,setVehicles] = useState<Vehicle[]>([]);
  const [page,setPage] = useState(1);
  const [hasMore,setHasMore] = useState(false);
  const [loading,setLoading] = useState(true);
  const [busy,setBusy] = useState(false);
  const [error,setError] = useState("");
  const [notice,setNotice] = useState("");
  const [pending,setPending] = useState<Vehicle | null>(null);
  const load = useCallback(async (signal?:AbortSignal) => {

    try {
      const [a,b] = await Promise.all([fetch("/api/fleet/types",{cache:"no-store",signal}),fetch("/api/fleet/vehicles?page="+page,{cache:"no-store",signal})]);
      if(!a.ok || !b.ok) throw new Error();
      const data = await b.json(); setTypes(await a.json()); setVehicles(data.items); setHasMore(data.hasMore); setError("");
    } catch { if(!signal?.aborted) setError("No se pudo cargar la flota."); }
    finally { if(!signal?.aborted) setLoading(false); }
  },[page]);
  useEffect(() => { const c=new AbortController(); void Promise.resolve().then(() => { if (!c.signal.aborted) return load(c.signal); }); return () => c.abort(); },[load]);

  async function create(e:FormEvent<HTMLFormElement>,resource:"types"|"vehicles") {
    e.preventDefault(); if(busy)return; const form=e.currentTarget; const data=new FormData(form);
    const payload=resource==="types"?{name:data.get("name"),maxWeightKg:Number(data.get("weight")),maxVolumeM3:Number(data.get("volume"))}:{typeId:data.get("type"),plate:data.get("plate")};
    setBusy(true);setError("");setNotice("");
    try {
      const r=await fetch("/api/fleet/"+resource,{method:"POST",headers:{"Content-Type":"application/json","X-TF-Request":"portal"},body:JSON.stringify(payload)});
      if(!r.ok){setError(r.status===409?"El registro ya existe.":"No se pudo guardar. Revisa los datos y permisos.");return;}
      form.reset();setNotice("Registro guardado.");setLoading(true);await load();
    }catch{setError("No se pudo conectar con la API.");}finally{setBusy(false);}
  }
  async function changeStatus(vehicle: Vehicle) {
    if (busy) return;
    setBusy(true); setError(""); setNotice("");
    try {
      const r = await fetch("/api/fleet/vehicles-status", {method:"POST", headers:{"Content-Type":"application/json","X-TF-Request":"portal"}, body:JSON.stringify({id:vehicle.id,isActive:!vehicle.isActive})});
      if (!r.ok) {
        const result = await r.json().catch(() => null);
        setError(result?.message ?? "No se pudo cambiar el estado de la unidad.");
        setPending(null); return;
      }
      setPending(null);
      setNotice(vehicle.isActive ? "Unidad dada de baja." : "Unidad reactivada.");
      setLoading(true); await load();
    } catch { setError("No se pudo conectar con la API."); }
    finally { setBusy(false); }
  }
  return <>
    {notice && <p role="status" className="fleetNotice">{notice}</p>}{error && <p role="alert" className="loginError">{error}</p>}
    <div className="moduleGrid">
      <section className="appPanel"><h2>Nuevo tipo de vehículo</h2><form className="fleetForm" onSubmit={e=>create(e,"types")}>
        <label>Modelo<input name="name" required maxLength={100}/></label>
        <label>Capacidad de carga (kg)<input name="weight" type="number" min=".01" max="100000" step=".01" required/></label>
        <label>Volumen (m³)<input name="volume" type="number" min=".001" max="1000" step=".001" required/></label>
        <button disabled={busy}>Registrar tipo</button>
      </form></section>
      <section className="appPanel"><h2>Registrar unidad</h2><form className="fleetForm" onSubmit={e=>create(e,"vehicles")}>
        <label>Tipo de vehículo<select name="type" required><option value="">Seleccionar modelo</option>{types.map(t=><option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
        <label>Placa<input name="plate" required minLength={4} maxLength={16} placeholder="Placa de la unidad"/></label>
        <button disabled={busy||types.length===0}>Registrar unidad</button>
      </form></section>
    </div>
    <section className="appPanel fleetTable"><h2>Unidades registradas</h2>
      {loading ? <p>Consultando registros...</p> : vehicles.length===0 ? <p>No hay unidades registradas.</p> : <div className="tableScroll"><table><thead><tr><th>Placa</th><th>Modelo</th><th>Carga (kg)</th><th>Volumen (m³)</th><th>Estado</th><th>Acciones</th></tr></thead><tbody>{vehicles.map(v=><tr key={v.id}><td>{v.plate}</td><td>{v.model}</td><td>{v.maxWeightKg.toLocaleString("es-PE")}</td><td>{v.maxVolumeM3}</td><td><span className={v.isActive?"fleetState":"fleetState fleetStateInactive"}>{v.isActive?(statuses[v.state]??v.state):"De baja"}</span></td><td><button type="button" className={v.isActive?"fleetAction fleetActionDanger":"fleetAction"} disabled={busy} onClick={()=>{setPending(v);setError("");setNotice("");}} aria-label={(v.isActive?"Dar de baja ":"Reactivar ")+v.plate}>{v.isActive?"Dar de baja":"Reactivar"}</button></td></tr>)}</tbody></table></div>}
      {pending && <div className="fleetConfirm" role="group" aria-label="Confirmar cambio de estado"><div><strong>{pending.isActive?"Dar de baja":"Reactivar"} {pending.plate}</strong><p>{pending.isActive?"La unidad dejará de estar disponible para cotizaciones. Se conservarán su registro y su historial.":"La unidad volverá a estar disponible para cotizaciones."}</p></div><div className="fleetConfirmActions"><button type="button" className="fleetAction" disabled={busy} onClick={()=>setPending(null)}>Cancelar</button><button type="button" className={pending.isActive?"fleetConfirmDanger":"fleetConfirmPrimary"} disabled={busy} onClick={()=>changeStatus(pending)}>{busy?"Guardando...":pending.isActive?"Confirmar baja":"Confirmar reactivación"}</button></div></div>}
      <div className="fleetPagination"><button disabled={page===1||loading||busy||!!pending} onClick={()=>{setLoading(true);setPage(p=>p-1);}}>Anterior</button><span>Página {page}</span><button disabled={!hasMore||loading||busy||!!pending} onClick={()=>{setLoading(true);setPage(p=>p+1);}}>Siguiente</button></div>
    </section>
  </>;
}
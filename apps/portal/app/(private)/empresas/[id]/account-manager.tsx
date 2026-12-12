"use client";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import type { Member } from "../../../../lib/companies";
const headers={"Content-Type":"application/json","X-TF-Request":"portal"};
export default function AccountManager({companyId,members}:{companyId:string;members:Member[]}){
 const router=useRouter(),[busy,setBusy]=useState(false),[error,setError]=useState(""),[notice,setNotice]=useState(""),[token,setToken]=useState(""),[pending,setPending]=useState<Member|null>(null);
 const active=members.find(m=>m.active);
 async function invite(e:FormEvent<HTMLFormElement>){e.preventDefault();if(busy||active)return;const email=new FormData(e.currentTarget).get("email");setBusy(true);setError("");setNotice("");setToken("");
  try{const r=await fetch("/api/companies/"+companyId+"/invitations",{method:"POST",headers,body:JSON.stringify({email,role:"Customer"})});const data=await r.json().catch(()=>null);if(!r.ok){setError(data?.message??"No se pudo generar la invitación.");return;}setToken(data.token);setNotice("Invitación válida durante 24 horas. Comparte el código por un canal autorizado.");}
  catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false)}
 }
 async function change(){if(!pending||busy)return;setBusy(true);setError("");setNotice("");
  try{const r=await fetch("/api/companies/"+companyId+"/membership-status",{method:"POST",headers,body:JSON.stringify({userId:pending.id,isActive:!pending.active})});if(!r.ok){setError((await r.json().catch(()=>null))?.message??"No se pudo modificar el acceso.");return;}setToken("");setNotice(pending.active?"Acceso desactivado.":"Acceso reactivado.");setPending(null);router.refresh();}
  catch{setError("No se pudo conectar con el servidor.");}finally{setBusy(false)}
 }
 return <>
  {notice&&<p className="fleetNotice" role="status">{notice}</p>}{error&&<p className="loginError" role="alert">{error}</p>}
  <section className="appPanel"><h2>Cuenta activa</h2>{active?<div className="panelHeading"><div><strong>{active.fullName}</strong><p>{active.email}</p></div><button type="button" className="fleetAction fleetActionDanger" disabled={busy} onClick={()=>setPending(active)}>Desactivar acceso</button></div>:<form className="fleetForm" onSubmit={invite}><p>No hay una cuenta activa. Genera una invitación para el correo de la empresa.</p><label>Correo de acceso<input type="email" name="email" required maxLength={254}/></label><button disabled={busy}>{busy?"Generando...":"Generar invitación"}</button></form>}
  {token&&<div className="fleetConfirm"><div className="fleetForm"><strong>Código de activación</strong><label>Copia este código<input readOnly value={token} onFocus={e=>e.target.select()}/></label><p>La empresa debe abrir /activar y establecer su propia contraseña. El código no se enviará por correo automáticamente.</p><button type="button" className="fleetAction" onClick={()=>setToken("")}>Ocultar código</button></div></div>}
  </section>
  {members.some(m=>!m.active)&&<section className="appPanel fleetTable"><h2>Accesos anteriores</h2><div className="tableScroll"><table className="portalTable"><thead><tr><th>Nombre</th><th>Correo</th><th>Estado</th><th>Acción</th></tr></thead><tbody>{members.filter(m=>!m.active).map(m=><tr key={m.id}><td>{m.fullName}</td><td>{m.email}</td><td>Inactivo</td><td><button className="fleetAction" disabled={busy||!!active} onClick={()=>setPending(m)}>Reactivar</button></td></tr>)}</tbody></table></div></section>}
  {pending&&<div className="fleetConfirm"><div><strong>{pending.active?"Desactivar":"Reactivar"} {pending.email}</strong><p>{pending.active?"Se cerrará el acceso a la empresa, pero se conservará su historial.":"Esta será la única cuenta activa de la empresa."}</p></div><div className="fleetConfirmActions"><button className="fleetAction" disabled={busy} onClick={()=>setPending(null)}>Cancelar</button><button className="fleetConfirmPrimary" disabled={busy} onClick={change}>Confirmar</button></div></div>}
 </>;
}

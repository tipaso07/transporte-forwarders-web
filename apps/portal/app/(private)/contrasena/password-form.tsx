"use client";
import { useState,type FormEvent } from "react";
import { useRouter } from "next/navigation";
import NewPasswordFields from "../../activar/new-password-fields";
export default function PasswordForm({destination="/",driver=false}:{destination?:string;driver?:boolean}={}){
 const [message,setMessage]=useState("");const [busy,setBusy]=useState(false);const router=useRouter();
 async function save(e:FormEvent<HTMLFormElement>){e.preventDefault();if(busy)return;const form=e.currentTarget;const d=new FormData(form);const current=d.get("current"),next=d.get("next"),confirm=d.get("confirm");if(next!==confirm){setMessage("Las contraseñas nuevas no coinciden.");return}setBusy(true);setMessage("");try{const r=await fetch("/api/auth/change-password",{method:"POST",headers:{"Content-Type":"application/json","X-TF-Request":"portal"},body:JSON.stringify({currentPassword:current,newPassword:next})});if(r.ok){form.reset();router.replace(destination);router.refresh();return}setMessage(r.status===429?"Demasiados intentos. Espera un momento.":r.status===400?"Verifica tu contraseña actual y los requisitos de la nueva.":"No se pudo cambiar la contraseña.")}catch{setMessage("No se pudo conectar con el servicio.")}finally{setBusy(false)}}
 return (
  <section className={driver?"driverCard driverLogin driverPassword":"appPanel settingsPanel"}>
   {driver?<h1>Cambiar contraseña</h1>:<h2>Credenciales</h2>}
   <form className={driver?undefined:"fleetForm"} onSubmit={save}>
    <label htmlFor="current-password">Contraseña actual</label>
    <input id="current-password" name="current" type="password" autoComplete="current-password" required maxLength={256}/>
    <NewPasswordFields name="next" label="Nueva contraseña" confirmationLabel="Confirmar nueva contraseña"/>
    <p className="passwordSessionNote">Al cambiarla, se cerrarán las sesiones existentes.</p>
    {message&&<p className="loginError" role="alert">{message}</p>}
    <button type="submit" disabled={busy}>{busy?"Guardando…":"Cambiar contraseña"}</button>
   </form>
  </section>
 );
}
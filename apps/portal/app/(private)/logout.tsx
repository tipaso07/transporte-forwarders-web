"use client";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { Icon } from "./icons";
export default function Logout({destination="/"}:{destination?:string}={}) {
  const router=useRouter();const [busy,setBusy]=useState(false);const [error,setError]=useState(false);
  async function logout(){setBusy(true);setError(false);try{const r=await fetch("/api/auth/logout",{method:"POST",headers:{"X-TF-Request":"portal"}});if(r.ok||r.status===401){router.replace(destination);router.refresh();return}setError(true)}catch{setError(true)}finally{setBusy(false)}}
  return <div className="logoutWrap"><button className="iconButton logoutButton" type="button" onClick={logout} disabled={busy} title="Cerrar sesión" aria-label={busy?"Cerrando sesión":"Cerrar sesión"}><Icon name="logout"/></button>{error&&<small className="logoutError" role="alert">No se pudo cerrar la sesión.</small>}</div>;
}
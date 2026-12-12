"use client";
import { useEffect,useRef,useState,type FormEvent } from "react";
import Script from "next/script";
import Link from "next/link";
export default function ActivateForm({siteKey,driver=false}:{siteKey?:string;driver?:boolean}){
 const [token,setToken]=useState(""),[ready,setReady]=useState(false),[busy,setBusy]=useState(false),[done,setDone]=useState(false),[error,setError]=useState("");
 const mount=useRef<HTMLDivElement>(null),widget=useRef<string|null>(null);
 useEffect(()=>{if(!siteKey||!ready||!mount.current||!window.turnstile)return;const api=window.turnstile;widget.current=api.render(mount.current,{sitekey:siteKey,action:"portal-login",callback:(v:string)=>setToken(v),"expired-callback":()=>setToken(""),"error-callback":()=>setToken("")});return()=>{if(widget.current)api.remove(widget.current);widget.current=null}},[siteKey,ready]);
 async function activate(e:FormEvent<HTMLFormElement>){e.preventDefault();if(busy)return;const d=new FormData(e.currentTarget);if(d.get("password")!==d.get("confirm")){setError("Las contraseñas no coinciden.");return;}setBusy(true);setError("");
 try{const r=await fetch(driver?"/api/auth/activate-driver":"/api/auth/accept-invitation",{method:"POST",headers:{"Content-Type":"application/json","X-TF-Request":"portal"},body:JSON.stringify({token:String(d.get("code")).trim(),name:d.get("name"),password:d.get("password"),turnstileToken:token||null})});if(r.ok){setDone(true);return;}setError(r.status===429?"Demasiados intentos. Espera un momento.":(await r.json().catch(()=>null))?.message??"No se pudo activar el acceso.");}
 catch{setError("No se pudo conectar con el servidor.");}finally{if(widget.current)window.turnstile?.reset(widget.current);setToken("");setBusy(false)}
 }
 if(done)return <p role="status">Cuenta activada. <Link className="textAction" href={driver?"/conductor/inicio":"/"}>Iniciar sesión</Link>.</p>;
 return <form onSubmit={activate}><label htmlFor="invite-code">Código de activación</label><input id="invite-code" name="code" required maxLength={43} minLength={43} autoComplete="off"/>{!driver&&<><label htmlFor="invite-name">Nombre de la cuenta</label><input id="invite-name" name="name" required maxLength={160}/></>}<label htmlFor="invite-password">Contraseña</label><input id="invite-password" name="password" type="password" minLength={12} maxLength={256} autoComplete="new-password" required/><label htmlFor="invite-confirm">Confirmar contraseña</label><input id="invite-confirm" name="confirm" type="password" minLength={12} maxLength={256} autoComplete="new-password" required/>{siteKey&&<><Script src="https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit" strategy="afterInteractive" onReady={()=>setReady(true)}/><div ref={mount} className="turnstileMount"/></>}{error&&<p role="alert" className="loginError">{error}</p>}<button type="submit" disabled={busy||Boolean(siteKey&&!token)}>{busy?"Activando...":"Activar cuenta"}</button></form>
}

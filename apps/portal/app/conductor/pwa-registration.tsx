"use client";
import {useEffect,useState} from "react";
type InstallEvent=Event&{prompt:()=>Promise<void>;userChoice:Promise<{outcome:string}>};
export default function PwaRegistration(){
 const [install,setInstall]=useState<InstallEvent|null>(null),[standalone,setStandalone]=useState(true),[help,setHelp]=useState(false);
 useEffect(()=>{
  if("serviceWorker" in navigator)navigator.serviceWorker.register("/conductor/sw.js",{scope:"/conductor/"}).catch(()=>{});
  const media=window.matchMedia("(display-mode: standalone)");
  function update(){setStandalone(media.matches||Boolean((navigator as Navigator&{standalone?:boolean}).standalone))}
  function before(e:Event){e.preventDefault();setInstall(e as InstallEvent)}
  function installed(){setStandalone(true);setInstall(null);setHelp(false)}
  update();media.addEventListener("change",update);window.addEventListener("beforeinstallprompt",before);window.addEventListener("appinstalled",installed);
  return()=>{media.removeEventListener("change",update);window.removeEventListener("beforeinstallprompt",before);window.removeEventListener("appinstalled",installed)}
 },[]);
 async function start(){if(!install){setHelp(v=>!v);return;}await install.prompt();await install.userChoice;setInstall(null);}
 if(standalone)return null;
 return (
  <div className="driverInstall">
   <button
    type="button"
    className="driverInstallButton"
    aria-expanded={install?undefined:help}
    aria-controls={install?undefined:"driver-install-help"}
    onClick={start}
   >
    {install?"Instalar aplicación":"Cómo instalar la aplicación"}
   </button>
   <div id="driver-install-help" hidden={!help}>
    <p><strong>iPhone</strong> · En Safari, toca Compartir y elige Agregar a pantalla de inicio. Si aparece Abrir como app web, actívalo. Luego toca Agregar.</p>
    <p><strong>Android</strong> · En Chrome, abre el menú de tres puntos, toca Instalar y crear acceso directo (o Agregar a pantalla principal) y elige Instalar.</p>
   </div>
  </div>
 );
}

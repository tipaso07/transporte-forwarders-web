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
 return <div className="driverInstall"><button className="driverInstallButton" onClick={start}>Instalar aplicación</button>{help&&<p>En Safari, toca Compartir → Agregar a inicio. En Chrome, abre el menú y elige Instalar aplicación o Agregar a pantalla de inicio.</p>}</div>
}

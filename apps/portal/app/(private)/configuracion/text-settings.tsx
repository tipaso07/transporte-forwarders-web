"use client";
import { useSyncExternalStore } from "react";
const EVENT="tf-portal-font-change", KEY="tf.portal.text-size";
type Size="compact"|"normal"|"large";
function subscribe(cb:()=>void){window.addEventListener(EVENT,cb);window.addEventListener("storage",cb);return()=>{window.removeEventListener(EVENT,cb);window.removeEventListener("storage",cb)}}
function get():Size{let v:string|null=null;try{v=localStorage.getItem(KEY)}catch{v=document.documentElement.getAttribute("data-portal-size")}return v==="compact"||v==="large"?v:"normal"}
export default function TextSettings(){
  const size=useSyncExternalStore(subscribe,get,()=>"normal");
  function choose(value:Size){try{localStorage.setItem(KEY,value)}catch{}document.documentElement.setAttribute("data-portal-size",value);window.dispatchEvent(new Event(EVENT))}
  return <section className="appPanel settingsPanel"><h2>Tamaño del texto</h2><p>Selecciona el tamaño que te resulte más cómodo. Se guardará en este navegador.</p><div className="textOptions" role="group" aria-label="Tamaño del texto">{([{key:"compact",name:"Compacto",sample:"A",desc:"90 %"}, {key:"normal",name:"Normal",sample:"A",desc:"100 %"}, {key:"large",name:"Grande",sample:"A",desc:"115 %"}] as const).map(option=><button type="button" key={option.key} className={`textOption ${size===option.key?"selected":""}`} aria-pressed={size===option.key} onClick={()=>choose(option.key)}><span className={`fontSample ${option.key}`}>{option.sample}</span><strong>{option.name}</strong><small>{option.desc}</small></button>)}</div><button type="button" className="resetSettings" onClick={()=>choose("normal")}>Restablecer tamaño predeterminado</button></section>
}
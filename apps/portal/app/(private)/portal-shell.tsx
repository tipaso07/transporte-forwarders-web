"use client";
import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import logo from "../../../web/app/logo-alt.png";
import type { PortalSession } from "../../lib/api";
import { Icon, type IconName } from "./icons";
import Logout from "./logout";
import { TextSizeToolbar } from "./text-size-toolbar";

const roleLabels:Record<string,string>={Administrator:"Administrador",Operations:"Operaciones",CustomerAdministrator:"Administrador de cliente",Customer:"Cliente"};
export function getRoleLabel(session:PortalSession) {
  return session.roles.map(x=>roleLabels[x]??x).concat(session.companies.length?Array.from(new Set(session.companies.map(c=>roleLabels[c.role]??c.role))):[]).join(" · ");
}
export default function PortalShell({session,children}:{session:PortalSession;children:React.ReactNode}) {
  const pathname=usePathname();
  const [quoteOverride,setQuoteOverride]=useState<{path:string;open:boolean}|null>(null);
  const [profileOpen,setProfileOpen]=useState(false);
  const [mobileOpen,setMobileOpen]=useState(false);
  const profileRef=useRef<HTMLDivElement>(null);
  const profileButton=useRef<HTMLButtonElement>(null);
  const menuButton=useRef<HTMLButtonElement>(null);
  useEffect(()=>{
    function dismiss(e:PointerEvent){if(profileRef.current&&!profileRef.current.contains(e.target as Node))setProfileOpen(false)}
    function onKey(e:KeyboardEvent){if(e.key==="Escape"){if(profileOpen){setProfileOpen(false);profileButton.current?.focus()}if(mobileOpen){setMobileOpen(false);menuButton.current?.focus()}}}
    document.addEventListener("pointerdown",dismiss);document.addEventListener("keydown",onKey);
    return()=>{document.removeEventListener("pointerdown",dismiss);document.removeEventListener("keydown",onKey)};
  },[profileOpen,mobileOpen]);
  useEffect(()=>{
    let saved:string|null=null;try{saved=localStorage.getItem("tf.portal.text-size")}catch{}
    if(saved==="compact"||saved==="normal"||saved==="large")document.documentElement.setAttribute("data-portal-size",saved);
  },[]);
  const isAdmin=session.roles.includes("Administrator");
  const isOperations=session.roles.includes("Operations");
  const isCompanyAdmin=session.companies.some(c=>c.role==="CustomerAdministrator");
  const isQuote=pathname.startsWith("/quote");
  const expanded=quoteOverride?.path===pathname?quoteOverride.open:isQuote;
  function link(href:string,label:string,icon:IconName){const current=pathname===href||pathname.startsWith(href+"/");return <Link href={href} className={`navItem ${current?"isCurrent":""}`} aria-current={current?"page":undefined} onClick={()=>setMobileOpen(false)}><Icon name={icon}/><span>{label}</span></Link>}
  const titles: Record<string,string> = {
    "/dashboard":"Inicio",
    "/quote":"Cotización estándar",
    "/quote/estandar":"Cotización estándar",
    "/quote/oportunidades":"Cotización de oportunidad",
    "/quote/solicitudes":"Solicitudes de cotización",
    "/tracking":"Seguimiento",
    "/flota":"Flota",
    "/tarifas":"Tarifas",
    "/empresas":"Empresas",
    "/empresas/nueva":"Registrar empresa",
    "/usuarios":"Mi empresa y usuarios",
    "/contrasena":"Cambiar contraseña",
  };
  const title = titles[pathname] ?? (pathname.startsWith("/empresas/") ? "Usuarios de la empresa" : "Portal");
  return <div className="appShell"><a className="skipPortalLink" href="#main-content">Ir al contenido</a>
    {mobileOpen&&<button type="button" className="sidebarBackdrop" aria-label="Cerrar menú" onClick={()=>setMobileOpen(false)}/>}
    <aside className={`appSidebar ${mobileOpen?"mobileOpen":""}`} id="portal-sidebar">
      <div className="sidebarBrandRow"><Link href="/dashboard" className="appBrand" onClick={()=>setMobileOpen(false)}><Image src={logo} alt="Transporte Forwarders" priority /></Link><button type="button" className="mobileClose iconButton" onClick={()=>setMobileOpen(false)} aria-label="Cerrar navegación"><Icon name="close"/></button></div>
      <nav aria-label="Navegación principal">
        {link("/dashboard","Inicio","home")}
        {!isAdmin||session.companies.length>0||isOperations?<><div className="navGroup"><button className={`navItem navDisclosure ${isQuote?"isCurrent":""}`} onClick={()=>setQuoteOverride({path:pathname,open:!expanded})} type="button" aria-expanded={expanded} aria-controls="quotation-nav"><Icon name="quote"/><span>Cotizaciones</span><Icon name="chevron" className={expanded?"chevron isOpen":"chevron"}/></button>
        <div className={`navChildrenReveal ${expanded?"isExpanded":""}`} id="quotation-nav" inert={!expanded} aria-hidden={!expanded}><div className="navChildrenClip"><div className="navChildren"><Link href="/quote/estandar" aria-current={pathname==="/quote/estandar"?"page":undefined} className={pathname==="/quote/estandar"?"isCurrent":""} onClick={()=>setMobileOpen(false)}>Cotización estándar</Link><Link href="/quote/solicitudes" aria-current={pathname==="/quote/solicitudes"?"page":undefined} className={pathname==="/quote/solicitudes"?"isCurrent":""} onClick={()=>setMobileOpen(false)}>Solicitudes</Link><Link href="/quote/oportunidades" aria-current={pathname==="/quote/oportunidades"?"page":undefined} className={pathname==="/quote/oportunidades"?"isCurrent":""} onClick={()=>setMobileOpen(false)}>Cotización de oportunidad</Link></div></div></div></div>
        {link("/tracking","Seguimiento","tracking")}</>:null}
        {isOperations&&link("/flota","Flota","truck")}{isOperations&&link("/tarifas","Tarifas","quote")}
        {isAdmin&&link("/empresas","Empresas","company")}
        {isCompanyAdmin&&link("/usuarios","Mi empresa y usuarios","users")}
      </nav>
      <div className="appSidebarFoot"><Icon name="shield"/><span>{getRoleLabel(session)}</span></div>
    </aside>
    <div className="appWorkspace">
      <header className="appTopbar"><div className="topbarLeft"><button ref={menuButton} type="button" className="mobileMenuButton iconButton" onClick={()=>setMobileOpen(v=>!v)} aria-label="Abrir navegación" aria-expanded={mobileOpen} aria-controls="portal-sidebar"><Icon name="menu"/></button><h1 className="topbarSection">{title}</h1><TextSizeToolbar/></div><div className="topbarActions">
        <div className="profileWrap" ref={profileRef}><button ref={profileButton} type="button" className="iconButton profileButton" title="Mi cuenta" aria-label="Mi cuenta" aria-expanded={profileOpen} aria-controls="profile-panel" onClick={()=>setProfileOpen(v=>!v)}><Icon name="user"/></button>
        {profileOpen&&<div className="profileMenu" id="profile-panel"><div className="profileDetails"><strong>{session.name||"Usuario"}</strong><span>{session.email}</span><small>{getRoleLabel(session)}</small></div><Link href="/contrasena" onClick={()=>setProfileOpen(false)}><Icon name="key"/>Cambiar contraseña</Link></div>}</div>
        <Logout/>
      </div></header>
      <main className="appMain" id="main-content">{children}</main>
    </div>
  </div>;
}
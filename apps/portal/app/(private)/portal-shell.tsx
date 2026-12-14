"use client";
import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import logo from "../../../web/app/logo-alt.png";
import type { PortalSession } from "../../lib/api";
import { canOpenWorkspacePage, resolveWorkspace, workspacePath } from "../../lib/workspace";
import { Icon, type IconName } from "./icons";
import Logout from "./logout";
import { TextSizeToolbar } from "./text-size-toolbar";

const roleLabels:Record<string,string>={Administrator:"Administrador",Operations:"Operaciones",Customer:"Cliente"};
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
  const area = resolveWorkspace(session);
  if (!area) return null;

  const customer = area === "clientes";
  const areaLabel = customer ? "Extranet de clientes" : "Intranet";
  const base = workspacePath(session);
  const isQuote = pathname.startsWith(base + "/cotizaciones/");
  const expanded = quoteOverride?.path === pathname ? quoteOverride.open : isQuote;
  const quotes = [
    { section: "cotizaciones/estandar", label: customer ? "Cotización estándar" : "Simular cotización" },
    { section: "cotizaciones/solicitudes", label: customer ? "Mis solicitudes" : "Solicitudes de cotización" },
    { section: "cotizaciones/oportunidades", label: customer ? "Cotización de oportunidad" : "Oportunidades Spot" },
  ];
  const trackingLabel = customer ? "Seguimiento" : "Pedidos";
  const titles: Record<string, string> = {
    [base]: "Inicio",
    ...Object.fromEntries(quotes.map(quote => [workspacePath(session, quote.section), quote.label])),
    [base + "/seguimiento"]: trackingLabel,
    [base + "/flota"]: "Flota",
    [base + "/vencimientos"]: "Vencimientos",
    [base + "/conductores"]: "Conductores",
    [base + "/tarifas"]: "Tarifas",
    [base + "/empresas"]: "Empresas",
    [base + "/cuentas-internas"]: "Cuentas internas",
    [base + "/empresas/nueva"]: "Registrar empresa",
    "/contrasena": "Cambiar contraseña",
  };
  const title = titles[pathname] ?? (pathname.startsWith(base + "/empresas/") ? "Cuenta de empresa" : "Inicio");

  function link(section: string, label: string, icon: IconName) {
    const href = workspacePath(session, section);
    const current = pathname === href || (section !== "" && pathname.startsWith(href + "/"));
    return <Link href={href} className={current ? "navItem isCurrent" : "navItem"}
      aria-current={current ? "page" : undefined} onClick={() => setMobileOpen(false)}><Icon name={icon}/><span>{label}</span></Link>;
  }
  return <div className="appShell"><a className="skipPortalLink" href="#main-content">Ir al contenido</a>
    {mobileOpen&&<button type="button" className="sidebarBackdrop" aria-label="Cerrar menú" onClick={()=>setMobileOpen(false)}/>}
    <aside className={`appSidebar ${mobileOpen?"mobileOpen":""}`} id="portal-sidebar">
      <div className="sidebarBrandRow"><Link href={base} className="appBrand" onClick={()=>setMobileOpen(false)}><Image src={logo} alt="Transporte Forwarders" priority /></Link><button type="button" className="mobileClose iconButton" onClick={()=>setMobileOpen(false)} aria-label="Cerrar navegación"><Icon name="close"/></button></div>
      <nav aria-label={areaLabel}>
        <p className="workspaceAreaLabel">{areaLabel}</p>
        {link("", "Inicio", "home")}
        {canOpenWorkspacePage(session, area, "commercial") && <>
          <div className="navGroup">
            <button className={isQuote ? "navItem navDisclosure isCurrent" : "navItem navDisclosure"}
              onClick={() => setQuoteOverride({ path: pathname, open: !expanded })}
              type="button" aria-expanded={expanded} aria-controls="quotation-nav">
              <Icon name="quote"/><span>Cotizaciones</span><Icon name="chevron" className={expanded ? "chevron isOpen" : "chevron"}/>
            </button>
            <div className={expanded ? "navChildrenReveal isExpanded" : "navChildrenReveal"} id="quotation-nav" inert={!expanded} aria-hidden={!expanded}>
              <div className="navChildrenClip"><div className="navChildren">
                {quotes.map(quote => {
                  const href = workspacePath(session, quote.section);
                  const current = pathname === href;
                  return <Link key={href} href={href} aria-current={current ? "page" : undefined}
                    className={current ? "isCurrent" : undefined} onClick={() => setMobileOpen(false)}>{quote.label}</Link>;
                })}
              </div></div>
            </div>
          </div>
          {link("seguimiento", trackingLabel, "tracking")}
        </>}
        {canOpenWorkspacePage(session, area, "operations") && <>{link("flota", "Flota", "truck")}{link("tarifas", "Tarifas", "quote")}</>}
        {canOpenWorkspacePage(session, area, "staff") && <>{link("conductores", "Conductores", "users")}{link("vencimientos", "Vencimientos", "shield")}</>}
        {canOpenWorkspacePage(session, area, "administrator") && <>{link("empresas", "Empresas", "company")}{link("cuentas-internas", "Cuentas internas", "users")}</>}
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

"use client";

import Image from "next/image";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useState } from "react";
import logo from "./logo.png";
import logoAlt from "./logo-alt.png";

export default function SiteHeader() {
  const pathname = usePathname();
  const isHome = pathname === "/";
  const [scrolled, setScrolled] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const closeMenu = () => setMenuOpen(false);

  useEffect(() => {
    if (!isHome) return;

    const hero = document.getElementById("inicio");
    if (!hero) return;

    const updateHeader = () => setScrolled(hero.getBoundingClientRect().top < -24);
    updateHeader();
    window.addEventListener("scroll", updateHeader, { passive: true });
    document.addEventListener("scroll", updateHeader, { passive: true, capture: true });

    return () => {
      window.removeEventListener("scroll", updateHeader);
      document.removeEventListener("scroll", updateHeader, true);
    };
  }, [isHome]);

  useEffect(() => {
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === "Escape") setMenuOpen(false);
    };
    document.body.style.overflow = menuOpen ? "hidden" : "";
    window.addEventListener("keydown", closeOnEscape);
    return () => {
      document.body.style.overflow = "";
      window.removeEventListener("keydown", closeOnEscape);
    };
  }, [menuOpen]);

  return <><header className={!isHome || scrolled ? "siteHeader isScrolled" : "siteHeader"}>
    <Link className="brand" href="/" aria-label="Ir al inicio">
      <Image className="brandLogo brandLogoLight" src={logoAlt} alt="Transporte Forwarders" priority />
      <Image className="brandLogo brandLogoColor" src={logo} alt="" aria-hidden="true" priority />
    </Link>
    <nav aria-label="Navegación principal">
      <Link href="/#nosotros">Nosotros</Link><Link href="/#servicios">Servicios</Link><Link href="/#flota">Flota</Link><Link href="/#cobertura">Cobertura</Link><Link href="/contacto">Contacto</Link>
      <Link className="trackingNav" href="/seguimiento">Seguimiento</Link>
    </nav>
    <div className="headerActions">
      <Link className="trackingMobile" href="/seguimiento">Seguimiento</Link>
      <a className="portal" href="https://portal.transportefwd.pe">Acceso extranet</a>
    </div>
    <button className="menuToggle" type="button" onClick={() => setMenuOpen(true)} aria-label="Abrir menú" aria-expanded={menuOpen} aria-controls="mobile-menu"><span/><span/><span/></button>
  </header>
  <button className={`menuBackdrop ${menuOpen ? "isOpen" : ""}`} type="button" onClick={() => setMenuOpen(false)} aria-label="Cerrar menú" tabIndex={menuOpen ? 0 : -1}/>
  <aside className={`mobileMenu ${menuOpen ? "isOpen" : ""}`} id="mobile-menu" aria-hidden={!menuOpen}>
    <div className="mobileMenuHead"><span>Menú</span><button type="button" onClick={() => setMenuOpen(false)} aria-label="Cerrar menú">×</button></div>
    <div className="mobileNav">
      <Link href="/#nosotros" onClick={closeMenu}>Nosotros</Link>
      <Link href="/#servicios" onClick={closeMenu}>Servicios</Link>
      <Link href="/#flota" onClick={closeMenu}>Flota</Link>
      <Link href="/#cobertura" onClick={closeMenu}>Cobertura</Link>
      <Link href="/contacto" onClick={closeMenu}>Contacto</Link>
      <Link href="/seguimiento" onClick={closeMenu}>Seguimiento</Link>
    </div>
    <a className="mobilePortal" href="https://portal.transportefwd.pe">Acceso extranet</a>
  </aside></>;
}

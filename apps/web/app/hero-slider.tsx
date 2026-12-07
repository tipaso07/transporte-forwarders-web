"use client";

import Image from "next/image";
import { useEffect, useState } from "react";

const slides = [
  { image: "/images/hero-puerto.png", title: "Potenciamos tu logística con una operación precisa.", description: "Soluciones de transporte terrestre para empresas, con cobertura nacional e internacional." },
  { image: "/images/hero-ruta.png", title: "Tu carga avanza con planificación y coordinación.", description: "Atendemos traslados, distribución y operaciones de contenedores según los requerimientos de cada servicio." },
  { image: "/images/hero-centro.png", title: "Conectamos rutas más allá de las fronteras.", description: "Transporte terrestre internacional para carga completa FCL y carga consolidada o suelta LCL." },
];

export default function HeroSlider() {
  const [active, setActive] = useState(0);
  useEffect(() => { const timer = window.setInterval(() => setActive((current) => (current + 1) % slides.length), 7000); return () => window.clearInterval(timer); }, []);

  return <section className="hero" id="inicio" aria-roledescription="carrusel" aria-label="Servicios de Transporte Forwarders">
    <div className="slides">{slides.map((slide, index) => <div className={`heroSlide ${index === active ? "isActive" : ""}`} key={slide.image} aria-hidden={index !== active}><Image src={slide.image} alt="" fill priority={index === 0} sizes="100vw"/><div className="heroShade"/></div>)}</div>
    <div className="heroContent"><h1>Transporte terrestre para tu carga.</h1><p className="lead">Soluciones de transporte y logística para empresas en Lima, provincias y rutas entre Perú y Bolivia.</p><div className="heroActions"><a className="cta" href="#cotiza">Solicitar cotización</a><a className="textLink" href="#servicios">Ver servicios</a></div></div>
    <div className="heroRail" aria-label="Seleccionar imagen">{slides.map((slide, index) => <button type="button" className={index === active ? "active" : ""} onClick={() => setActive(index)} key={slide.image} aria-label={`Mostrar imagen ${index + 1}`} aria-current={index === active ? "true" : undefined}><span/></button>)}</div>
  </section>;
}

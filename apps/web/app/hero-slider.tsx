"use client";

import Image from "next/image";
import { useEffect, useState } from "react";

const slides = [
  { image: "/images/hero-puerto.png", eyebrow: "TRANSPORTE DE CARGA Y LOGÍSTICA", title: "Potenciamos tu logística con una operación precisa.", description: "Soluciones de transporte terrestre para empresas, con cobertura nacional e internacional." },
  { image: "/images/hero-ruta.png", eyebrow: "LIMA Y PROVINCIAS", title: "Tu carga avanza con planificación y coordinación.", description: "Atendemos traslados, distribución y operaciones de contenedores según los requerimientos de cada servicio." },
  { image: "/images/hero-centro.png", eyebrow: "PERÚ Y BOLIVIA", title: "Conectamos rutas más allá de las fronteras.", description: "Transporte terrestre internacional para carga completa FCL y carga consolidada o suelta LCL." },
];

export default function HeroSlider() {
  const [active, setActive] = useState(0);
  useEffect(() => { const timer = window.setInterval(() => setActive((current) => (current + 1) % slides.length), 7000); return () => window.clearInterval(timer); }, []);

  return <section className="hero" id="inicio" aria-roledescription="carrusel" aria-label="Servicios de Transporte Forwarders">
    <div className="slides">{slides.map((slide, index) => <div className={`heroSlide ${index === active ? "isActive" : ""}`} key={slide.image} aria-hidden={index !== active}><Image src={slide.image} alt="" fill priority={index === 0} sizes="100vw"/><div className="heroShade"/></div>)}</div>
    <div className="heroContent" key={active}><p className="tag">{slides[active].eyebrow}</p><h1>{slides[active].title}</h1><p className="lead">{slides[active].description}</p><div className="heroActions"><a className="cta" href="#cotiza">Solicitar cotización</a><a className="textLink" href="#servicios">Ver servicios</a></div></div>
    <div className="heroRail" aria-label="Seleccionar imagen">{slides.map((slide, index) => <button className={index === active ? "active" : ""} onClick={() => setActive(index)} key={slide.image} aria-label={`Mostrar imagen ${index + 1}`}><span/></button>)}</div>
  </section>;
}

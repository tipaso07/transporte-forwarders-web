"use client";

import Image from "next/image";
import { useEffect, useState } from "react";

const slides = [
  { image: "/images/hero-puerto-rotulacion-oficial-hd.webp", title: "Potencia tu logística conectando millas con precisión.", description: "Soluciones de transporte y logística adaptadas a las necesidades de cada operación." },
  { image: "/images/hero-ruta-rotulacion-oficial-hd.webp", title: "Movemos tu carga, impulsamos tu negocio.", description: "Transporte de carga, contenedores y distribución con atención personalizada." },
  { image: "/images/hero-centro-rotulacion-oficial-hd.webp", title: "Perú y Bolivia conectando rutas.", description: "Transporte terrestre internacional en modalidad FCL y carga consolidada o suelta LCL." },
];

export default function HeroSlider() {
  const [active, setActive] = useState(0);
  useEffect(() => { const timer = window.setInterval(() => setActive((current) => (current + 1) % slides.length), 7000); return () => window.clearInterval(timer); }, []);

  return <section className="hero" id="inicio" aria-roledescription="carrusel" aria-label="Servicios de Transporte Forwarders">
    <div className="slides">{slides.map((slide, index) => <div className={`heroSlide ${index === active ? "isActive" : ""}`} key={slide.image} aria-hidden={index !== active}><Image src={slide.image} alt="" fill unoptimized loading="eager" fetchPriority={index === 0 ? "high" : "auto"} sizes="100vw"/><div className="heroShade"/></div>)}</div>
    <div className="heroContent"><h1>Potencia tu logística conectando millas con precisión.</h1><p className="lead">Soluciones de transporte y logística adaptadas a las necesidades de cada cliente, con atención personalizada, flexibilidad operativa y compromiso con la seguridad.</p><div className="heroActions"><a className="cta" href="#cotiza">Solicitar cotización</a></div></div>
    <div className="heroRail" aria-label="Seleccionar imagen">{slides.map((slide, index) => <button type="button" className={index === active ? "active" : ""} onClick={() => setActive(index)} key={slide.image} aria-label={`Mostrar imagen ${index + 1}`} aria-current={index === active ? "true" : undefined}><span/></button>)}</div>
  </section>;
}

import Image from "next/image";
import FleetCarousel from "./fleet-carousel";
import HeroSlider from "./hero-slider";
import QuoteSection from "./quote-section";

const services = [
  { title: "Transporte de carga", text: "Trasladamos mercancías con eficiencia, seguridad y coordinación, adaptándonos a los requerimientos de cada operación.", image: "/images/services/transporte-carga.jpg" },
  { title: "Transporte de contenedores", text: "Brindamos soluciones para el traslado de contenedores, con una gestión flexible y orientada al cumplimiento de las condiciones acordadas.", image: "/images/services/contenedores.jpg" },
  { title: "Distribución door to door", text: "Ofrecemos soluciones de distribución para acercar las mercancías a su destino final, de acuerdo con los requerimientos del servicio.", image: "/images/services/distribucion-profesional.jpg" },
  { title: "Soluciones logísticas complementarias", text: "Coordinamos servicios adaptados a las necesidades de cada cliente, buscando optimizar sus operaciones y brindar una atención personalizada.", image: "/images/services/operacion-logistica.jpg" },
];

const values = [
  { title: "Seguridad y confianza", text: "Protegemos cada operación con procesos claros y seguimiento responsable." },
  { title: "Flexibilidad y eficiencia", text: "Evaluamos alternativas para responder a las condiciones de cada servicio." },
  { title: "Atención personalizada", text: "Acompañamos a cada cliente con comunicación directa y cercana." },
  { title: "Tarifas competitivas", text: "Construimos propuestas equilibradas para cada necesidad operativa." },
];

const fleet = [
  { model: "Chevrolet FVR32ML", capacity: "17,6 t", volume: "61 m³", image: "/images/brochure/chevrolet-logo.png", style: "chevrolet" },
  { model: "Foton Aumark", capacity: "2 t", volume: "11 m³", image: "/images/brochure/foton-logo.png", style: "foton" },
  { model: "Hino Dutro", capacity: "4,5 t", volume: "29 m³", image: "/images/brochure/hino-dutro-logo.png", style: "" },
  { model: "Hino FC", capacity: "6,5 t", volume: "49 m³", image: "/images/brochure/hino-fc-logo.png", style: "hino-fc" },
  { model: "Volkswagen 24.250E", capacity: "15 t", volume: "50 m³", image: "/images/brochure/volkswagen-logo.png", style: "volkswagen" },
  { model: "Hyundai H100 Truck", capacity: "2 t", volume: "11 m³", image: "/images/brochure/hyundai-logo.png", style: "hyundai" },
];

export default function Home() {
  return (
    <main>
      <HeroSlider />

      <section className="about" id="nosotros">
        <div className="aboutCopy"><div className="aboutStatement"><h2>Nosotros</h2></div><div className="aboutBody"><p>Brindamos soluciones de transporte y logística adaptadas a las necesidades de cada cliente, destacándonos por nuestra atención personalizada, flexibilidad operativa, tarifas competitivas y compromiso con la seguridad y eficiencia, construyendo día a día relaciones de confianza y convirtiéndonos en aliados estratégicos de nuestros clientes.</p></div></div>
        <figure className="aboutTeamVisual"><Image src="/images/brochure/flota-cascadia.png" alt="Flota Freightliner Cascadia de Transporte Forwarders" fill sizes="(max-width: 620px) 100vw, 56vw" /></figure>
      </section>

      <section className="values" aria-labelledby="valores-title">
        <div className="sectionHeader"><div><h2 id="valores-title">Nuestros valores</h2></div></div>
        <div className="valuesGrid">{values.map((value, index) => <article key={value.title}><span className="valueIcon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round">{index === 0 ? <><path d="M12 3 20 6v5c0 5-3.5 8-8 10-4.5-2-8-5-8-10V6z"/><path d="m8 12 3 3 5-6"/></> : index === 1 ? <><circle cx="12" cy="12" r="8"/><path d="M12 7v5l3 2M5 4H2v3M19 20h3v-3"/></> : index === 2 ? <><circle cx="12" cy="9" r="3"/><path d="M6 20v-2a6 6 0 0 1 12 0v2M4 12V9a8 8 0 0 1 16 0v3M4 12h2v3H4zM18 12h2v3h-2z"/></> : <><circle cx="12" cy="12" r="9"/><path d="M9 8h.01M15 16h.01M16 8l-8 8"/></>}</svg></span><div><h3>{value.title}</h3><p>{value.text}</p></div></article>)}</div>
      </section>

      <section className="services" id="servicios">
        <div className="servicesComposition"><div className="servicesIntro"><h2>Movemos tu carga, impulsamos tu negocio</h2></div><div className="serviceList">{services.map((service) => <article key={service.title} className="serviceCard"><div className="serviceCardContent"><h3>{service.title}</h3><p>{service.text}</p></div></article>)}</div><figure className="servicesTruck"><Image src="/images/brochure/cascadia-operacion.png" alt="Freightliner Cascadia de Transporte Forwarders" fill sizes="(max-width: 900px) 100vw, 50vw" /></figure></div>
        <a className="coverageLink servicesLink" href="#cotiza">Solicitar cotización</a>
      </section>

      <section className="fleet" id="flota">
        <div className="sectionHeader fleetHeader"><div><h2>Unidades preparadas para mover tu negocio</h2></div><p className="fleetRange">De 2 a 17,6 toneladas · Hasta 61 m³</p></div>
        <FleetCarousel vehicles={fleet} />
      </section>

      <section className="freightliner" aria-labelledby="freightliner-title">
        <div><p className="freightlinerLabel">Nuevos Freightliner Cascadia</p><h2 id="freightliner-title">Servicios a Lima y provincia</h2></div>
        <Image className="cascadiaTruck" src="/images/brochure/cascadia-logo.png" alt="Freightliner Cascadia" width={1800} height={620} />
      </section>

      <section className="coverage" id="cobertura">
        <div className="coverageCopy"><h2><span>Perú y Bolivia</span> conectando rutas</h2><p>Llevamos tu carga más allá de las fronteras con soluciones de transporte terrestre internacional en modalidad de carga FCL y carga consolidada o suelta (LCL).</p><a className="coverageLink" href="#cotiza">Consultar una ruta</a><div className="routeFlags" aria-label="Banderas de Perú y Bolivia"><svg role="img" aria-label="Perú" viewBox="0 0 90 60"><path fill="#D91023" d="M0 0h90v60H0z"/><path fill="#fff" d="M30 0h30v60H30z"/></svg><svg role="img" aria-label="Bolivia" viewBox="0 0 90 60"><path fill="#D52B1E" d="M0 0h90v20H0z"/><path fill="#F9E300" d="M0 20h90v20H0z"/><path fill="#007934" d="M0 40h90v20H0z"/></svg></div></div>
      </section>

      <section className="benefits" aria-labelledby="beneficios-title">
        <div className="benefitsCopy"><h2 id="beneficios-title">Beneficios</h2>
        <ul><li><strong>Coordinación integral:</strong> facilitamos la gestión de tus operaciones.</li><li><strong>Planificación eficiente:</strong> promovemos una mejor organización de cada traslado.</li><li><strong>Flexibilidad operativa:</strong> buscamos alternativas según tus requerimientos.</li><li><strong>Soluciones personalizadas:</strong> cada operación merece una propuesta adecuada.</li><li><strong>Alianza estratégica:</strong> crecemos junto a nuestros clientes.</li></ul>
        </div><div className="benefitsPhotos"><figure><Image src="/images/brochure/flota-cascadia.png" alt="Flota Freightliner Cascadia" fill sizes="(max-width: 900px) 50vw, 25vw" /></figure><figure><Image src="/images/brochure/conductor.png" alt="Conductor durante una operación" fill sizes="(max-width: 900px) 50vw, 25vw" /></figure><figure><Image src="/images/brochure/cascadia-operacion.png" alt="Freightliner Cascadia en operación" fill sizes="(max-width: 900px) 50vw, 25vw" /></figure></div>
      </section>

      <QuoteSection />
    </main>
  );
}

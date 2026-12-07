import Image from "next/image";
import FleetCarousel from "./fleet-carousel";
import HeroSlider from "./hero-slider";
import QuoteSection from "./quote-section";

const services = [
  { title: "Transporte de carga", text: "Planificación y traslado según volumen, ruta y condiciones operativas.", image: "/images/services/transporte-carga.jpg" },
  { title: "Transporte de contenedores", text: "Coordinación de unidades para operaciones portuarias y logísticas.", image: "/images/services/contenedores.jpg" },
  { title: "Distribución door to door", text: "Rutas organizadas para acompañar cada punto de entrega.", image: "/images/services/distribucion-profesional.jpg" },
  { title: "Soluciones logísticas", text: "Servicios complementarios adaptados a cada requerimiento.", image: "/images/services/operacion-logistica.jpg" },
];

const fleet = [
  { model: "Chevrolet FVR32ML", capacity: "17,6 t", volume: "61 m³", image: "/images/fleet/chevrolet-fvr.jpg", style: "chevrolet" },
  { model: "Foton Aumark", capacity: "2 t", volume: "11 m³", image: "/images/fleet/foton-aumark-gallery.png", style: "foton" },
  { model: "Hino Dutro", capacity: "4,5 t", volume: "29 m³", image: "/images/fleet/hino-dutro-studio-alt.jpg", style: "" },
  { model: "Hino FC", capacity: "6,5 t", volume: "49 m³", image: "/images/fleet/hino-fc-gallery.jpg", style: "" },
  { model: "Volkswagen 24.250E", capacity: "15 t", volume: "50 m³", image: "/images/fleet/volkswagen-24250-gallery.jpg", style: "volkswagen" },
  { model: "Hyundai H100 Truck", capacity: "2 t", volume: "11 m³", image: "/images/fleet/hyundai-h100-gallery.jpg", style: "" },
];

export default function Home() {
  return (
    <main>
      <HeroSlider />

      <section className="capabilityStrip" aria-label="Cobertura y capacidades">
        <p><strong>Planificación previa</strong><span>Antes de cada operación</span></p>
        <p><strong>Comunicación clara</strong><span>Durante todo el traslado</span></p>
        <p><strong>Lima y provincias</strong><span>Cobertura nacional</span></p>
        <p><strong>Unidades según la carga</strong><span>Asignación operativa</span></p>
      </section>

      <section className="services" id="servicios">
        <div className="sectionHeader">
          <div><h2>Servicios</h2></div>
        </div>
        <div className="serviceList">
          {services.map((service) => <article key={service.title} className="serviceCard">
            <Image src={service.image} alt="" fill sizes="(max-width: 900px) 100vw, 50vw" />
            <div className="serviceShade" />
            <div className="serviceCardContent"><h3>{service.title}</h3><p>{service.text}</p><a href="#cotiza">Solicitar información <span aria-hidden="true">↗</span></a></div>
          </article>)}
        </div>
      </section>

      <section className="coverage" id="cobertura">
        <div className="coverageCopy"><h2>Cobertura nacional e internacional</h2><p>Coordinamos operaciones terrestres, desde Lima y provincias hasta rutas entre Perú y Bolivia.</p><a className="coverageLink" href="#cotiza">Consultar una ruta</a></div>
        <figure className="coverageVisual">
          <Image src="/images/coverage/ruta-andina-bolivia.jpg" alt="Ruta de montaña en los Andes bolivianos" fill sizes="(max-width: 900px) 100vw, 50vw" />
          <figcaption><span>Perú</span><i aria-hidden="true"/><span>Bolivia</span></figcaption>
        </figure>
      </section>

      <section className="fleet" id="flota">
        <div className="sectionHeader fleetHeader">
          <div><h2>Flota disponible</h2></div>
          <p className="fleetRange">De 2 a 17,6 toneladas · Hasta 61 m³</p>
        </div>
        <FleetCarousel vehicles={fleet} />
      </section>

      <section className="about" id="nosotros">
        <div className="aboutCopy">
          <div className="aboutStatement"><h2>Un aliado para operaciones que necesitan avanzar.</h2></div>
          <div className="aboutBody">
            <p>Brindamos soluciones de transporte terrestre y logística para operaciones empresariales, con atención personalizada, flexibilidad operativa y compromiso con la seguridad y la eficiencia.</p>
          </div>
        </div>
        <figure className="aboutTeamVisual">
          <Image
            src="/images/about/equipo-operacion.jpg"
            alt="Operación de carga en una unidad de reparto"
            fill
            sizes="(max-width: 620px) 100vw, 56vw"
          />
        </figure>
      </section>

      <QuoteSection />
    </main>
  );
}

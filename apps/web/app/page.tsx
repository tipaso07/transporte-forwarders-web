import HeroSlider from "./hero-slider";
import QuoteSection from "./quote-section";

const services = [
  { title: "Transporte de carga", text: "Trasladamos mercancías con coordinación y atención a las condiciones particulares de cada operación.", detail: "Carga general · Operaciones programadas" },
  { title: "Transporte de contenedores", text: "Coordinamos el traslado de contenedores con una gestión flexible y orientada al cumplimiento de las condiciones acordadas.", detail: "Operación portuaria · Contenedores" },
  { title: "Distribución door to door", text: "Acercamos las mercancías a su destino final de acuerdo con la ruta y los requerimientos del servicio.", detail: "Lima · Provincias" },
  { title: "Soluciones logísticas", text: "Articulamos servicios complementarios para optimizar la operación y brindar una atención personalizada.", detail: "Coordinación integral · A medida" },
];

const fleet = [
  { model: "Chevrolet FVR32ML", capacity: "17,6 t", volume: "61 m³", type: "Carga pesada" },
  { model: "Foton Aumark", capacity: "2 t", volume: "11 m³", type: "Distribución" },
  { model: "Hino Dutro", capacity: "4,5 t", volume: "29 m³", type: "Carga media" },
  { model: "Hino FC", capacity: "6,5 t", volume: "49 m³", type: "Carga media" },
  { model: "Volkswagen 24.250E", capacity: "15 t", volume: "50 m³", type: "Carga pesada" },
  { model: "Hyundai H100 Truck", capacity: "2 t", volume: "11 m³", type: "Distribución" },
];

const strengths = [
  ["Coordinación integral", "Facilitamos la gestión de cada operación mediante una comunicación directa."],
  ["Planificación eficiente", "Organizamos los recursos y condiciones necesarios para cada traslado."],
  ["Flexibilidad operativa", "Evaluamos alternativas de acuerdo con los requerimientos del servicio."],
  ["Atención personalizada", "Acompañamos al cliente antes, durante y después de la operación."],
];

export default function Home() {
  return (
    <main>
      <HeroSlider />

      <section className="capabilityStrip" aria-label="Cobertura y capacidades">
        <p><strong>Lima y provincias</strong><span>Cobertura nacional</span></p>
        <p><strong>Perú y Bolivia</strong><span>Transporte internacional</span></p>
        <p><strong>FCL y LCL</strong><span>Carga completa y consolidada</span></p>
        <p><strong>Flota diversificada</strong><span>Unidades según la operación</span></p>
      </section>

      <section className="about" id="nosotros">
        <div className="aboutStatement"><p className="tag">TRANSPORTE FORWARDERS S.A.C.</p><h2>Transporte que responde a las necesidades de cada operación.</h2></div>
        <div className="aboutBody">
          <p className="aboutLead">Brindamos soluciones de transporte y logística adaptadas a cada cliente.</p>
          <p>Nos distinguimos por una atención personalizada, flexibilidad operativa, tarifas competitivas y compromiso con la seguridad y la eficiencia. Nuestro propósito es construir relaciones de confianza y convertirnos en un aliado estratégico para cada empresa.</p>
          <a className="inlineLink" href="#servicios">Conocer nuestros servicios</a>
        </div>
      </section>

      <section className="services" id="servicios">
        <div className="sectionHeader">
          <div><p className="tag">SERVICIOS</p><h2>Soluciones organizadas alrededor de tu operación.</h2></div>
          <p>Evaluamos la carga, el recorrido y las condiciones del servicio para asignar una solución adecuada.</p>
        </div>
        <div className="serviceList">
          {services.map((service) => <article key={service.title}><p className="serviceDetail">{service.detail}</p><h3>{service.title}</h3><p>{service.text}</p><a href="#cotiza">Solicitar información</a></article>)}
        </div>
      </section>

      <section className="fleet" id="flota">
        <div className="sectionHeader fleetHeader">
          <div><p className="tag">FLOTA</p><h2>Capacidad para cada operación.</h2></div>
          <p className="fleetRange">De 2 a 17,6 toneladas · Hasta 61 m³</p>
        </div>
        <div className="fleetGrid">
          {fleet.map((vehicle) => (
            <article className="fleetCard" key={vehicle.model}>
              <div className="vehiclePhoto" aria-label={`Espacio reservado para fotografía de ${vehicle.model}`}>
              </div>
              <div className="fleetInfo"><p>{vehicle.type}</p><h3>{vehicle.model}</h3><dl><div><dt>Carga máxima</dt><dd>{vehicle.capacity}</dd></div><div><dt>Volumen</dt><dd>{vehicle.volume}</dd></div></dl></div>
            </article>
          ))}
        </div>
      </section>

      <section className="coverage" id="cobertura">
        <div className="coverageCopy"><p className="tag">COBERTURA</p><h2>Conectamos rutas dentro y fuera del país.</h2><p>Atendemos operaciones en Lima y provincias, además de transporte terrestre internacional entre Perú y Bolivia en modalidad de carga completa (FCL) y carga consolidada o suelta (LCL).</p><a className="cta ctaLight" href="#cotiza">Consultar una ruta</a></div>
        <div className="coveragePhoto" role="img" aria-label="Espacio reservado para una fotografía de cobertura o una unidad en ruta" />
      </section>

      <section className="strengths">
        <div className="strengthsIntro"><p className="tag">POR QUÉ ELEGIRNOS</p><h2>Una relación operativa basada en confianza.</h2></div>
        <div className="strengthsList">{strengths.map(([title, text]) => <article key={title}><h3>{title}</h3><p>{text}</p></article>)}</div>
      </section>

      <QuoteSection />
    </main>
  );
}

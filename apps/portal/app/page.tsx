import Image from "next/image";

const capabilities = [
  "Seguimiento de operaciones",
  "Consulta de documentos",
  "Evidencias de entrega",
  "Estado de servicios",
];

export default function PortalPage() {
  return (
    <main className="portalPage">
      <section className="portalBrand">
        <a className="portalLogo" href="https://transportefwd.pe" aria-label="Volver a Transporte Forwarders">
          <Image src="/logo.png" alt="Transporte Forwarders" width={240} height={98} priority />
        </a>
        <div className="portalCopy">
          <p className="eyebrow">PORTAL DE CLIENTES</p>
          <h1>Control y visibilidad para cada operación.</h1>
          <p>La extranet centralizará la información operativa y documental de los servicios contratados.</p>
        </div>
        <ul>{capabilities.map((capability) => <li key={capability}>{capability}</li>)}</ul>
      </section>

      <section className="portalAccess" aria-labelledby="access-title">
        <div className="accessCard">
          <span className="statusBadge">En implementación</span>
          <p className="eyebrow">ACCESO SEGURO</p>
          <h2 id="access-title">Ingresa a tu cuenta</h2>
          <p className="accessIntro">El acceso estará disponible cuando finalice la implementación de la extranet.</p>
          <form>
            <label htmlFor="portal-user">Usuario</label>
            <input id="portal-user" type="text" placeholder="Usuario asignado" disabled />
            <label htmlFor="portal-password">Contraseña</label>
            <input id="portal-password" type="password" placeholder="Contraseña" disabled />
            <button type="button" disabled>Ingresar</button>
          </form>
          <p className="supportText">Mientras habilitamos el portal, comunícate con tu responsable comercial para consultar una operación.</p>
          <a className="backLink" href="https://transportefwd.pe">Volver al sitio web</a>
        </div>
      </section>
    </main>
  );
}

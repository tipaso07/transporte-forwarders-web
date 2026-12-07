export default function PortalPage() {
  return (
    <main className="portalPage">
      <section className="portalBrand">
        <a className="portalWordmark" href="https://transfwd.pe" aria-label="Volver a Transporte Forwarders">
          <span>Transporte</span>
          <small>Forwarders S.A.C.</small>
        </a>
        <div className="portalCopy">
          <h1>Extranet</h1>
          <p>Acceso para clientes de Transporte Forwarders.</p>
        </div>
      </section>

      <section className="portalAccess" aria-labelledby="access-title">
        <div className="accessCard">
          <h2 id="access-title">Ingresa a tu cuenta</h2>
          <form>
            <label htmlFor="portal-user">Usuario</label>
            <input id="portal-user" type="text" placeholder="Usuario asignado" disabled />
            <label htmlFor="portal-password">Contraseña</label>
            <input id="portal-password" type="password" placeholder="Contraseña" disabled />
            <button type="button" disabled>Ingresar</button>
          </form>
          <p className="accessAvailability">El acceso estará disponible próximamente.</p>
          <a className="backLink" href="https://transfwd.pe">Volver al sitio web</a>
        </div>
      </section>
    </main>
  );
}

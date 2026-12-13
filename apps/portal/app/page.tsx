import Image from "next/image";
import Link from "next/link";
import LoginForm from "./login-form";
import { localPasswordRecoveryEnabled } from "../lib/local-password-recovery";
import logoAlt from "../../web/app/logo-alt.png";
import portalBackground from "../../web/public/images/centro-operaciones-panoramica.png";

export default function PortalPage() {
  return (
    <main className="portalPage">
      <header className="portalHeader">
        <a className="portalWordmark" href="https://transfwd.pe" aria-label="Volver a Transporte Forwarders">
          <Image src={logoAlt} alt="Transporte Forwarders S.A.C." priority />
        </a>
        <a className="portalReturn" href="https://transfwd.pe">Volver al sitio web</a>
      </header>

      <section
        className="portalAccess"
        aria-label="Acceso de clientes"
        style={{ backgroundImage: `linear-gradient(rgba(0, 0, 89, .56), rgba(0, 0, 89, .56)), url(${portalBackground.src})` }}
      >
        <div className="accessCard">
          <LoginForm siteKey={process.env.TURNSTILE_SITE_KEY} allowPasswordRecovery={localPasswordRecoveryEnabled()} />
          <Link className="accountActivationLink" href="/activar">Activar cuenta</Link>
        </div>
      </section>
    </main>
  );
}

import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { customerAccessEnabled } from "../../lib/customer-access";
import AccessRequestForm from "./request-form";

export const metadata: Metadata = {
  title: "Solicitar acceso | Transporte Forwarders",
  robots: { index: false, follow: false },
};
export const dynamic = "force-dynamic";

export default function RequestAccess() {
  if (!customerAccessEnabled()) notFound();

  return <main className="portalPage">
    <section className="portalAccess">
      <div className="accessCard accessRequestCard">
        <h1>Solicitar acceso</h1>
        <p>El equipo revisará tu solicitud y se pondrá en contacto si necesita confirmar algún dato.</p>
        <AccessRequestForm siteKey={process.env.TURNSTILE_SITE_KEY} />
        <Link className="textAction" href="/">Volver al inicio de sesión</Link>
      </div>
    </section>
  </main>;
}

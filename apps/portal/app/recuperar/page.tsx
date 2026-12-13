import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { passwordRecoveryEnabled, localPasswordRecoveryEnabled } from "../../lib/password-recovery";
import RequestResetForm from "./request-reset-form";

export const metadata: Metadata = {
  title: "Recuperar contraseña",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};
export const dynamic = "force-dynamic";

export default function RecoveryPage() {
  if (!passwordRecoveryEnabled()) notFound();
  return <main className="portalPage"><section className="portalAccess"><div className="accessCard">
    <div className="staffVerification">
      <h1>Recuperar contraseña</h1>
      <RequestResetForm local={localPasswordRecoveryEnabled()} siteKey={process.env.TURNSTILE_SITE_KEY} />
      <Link className="textAction" href="/">Volver al inicio de sesión</Link>
    </div>
  </div></section></main>;
}

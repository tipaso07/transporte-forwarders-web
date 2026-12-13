import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { localPasswordRecoveryEnabled } from "../../lib/local-password-recovery";
import RequestResetForm from "./request-reset-form";

export const metadata: Metadata = {
  title: "Recuperar contraseña",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};
export const dynamic = "force-dynamic";

export default function RecoveryPage() {
  if (!localPasswordRecoveryEnabled()) notFound();
  return <main className="portalPage"><section className="portalAccess"><div className="accessCard">
    <div className="staffVerification">
      <h1>Recuperar contraseña</h1>
      <RequestResetForm />
      <Link className="textAction" href="/">Volver al inicio de sesión</Link>
    </div>
  </div></section></main>;
}

import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { localPasswordRecoveryEnabled } from "../../lib/local-password-recovery";
import ResetPasswordForm from "./reset-password-form";

export const metadata: Metadata = {
  title: "Restablecer contraseña",
  robots: { index: false, follow: false },
  referrer: "no-referrer",
};
export const dynamic = "force-dynamic";

export default function ResetPage() {
  if (!localPasswordRecoveryEnabled()) notFound();
  return <main className="portalPage"><section className="portalAccess"><div className="accessCard">
    <div className="staffVerification">
      <h1>Restablecer contraseña</h1>
      <ResetPasswordForm />
    </div>
  </div></section></main>;
}

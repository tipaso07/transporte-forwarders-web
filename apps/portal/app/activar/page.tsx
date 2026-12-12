import Link from "next/link";
import ActivateForm from "./activate-form";
export default function Activate(){return <main className="portalPage"><section className="portalAccess"><div className="accessCard"><h1>Activar cuenta</h1><ActivateForm siteKey={process.env.TURNSTILE_SITE_KEY}/><Link className="textAction" href="/">Volver al inicio de sesión</Link></div></section></main>}

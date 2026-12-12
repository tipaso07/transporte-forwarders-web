import Link from "next/link";
import DriverHeader from "../driver-header";
import ActivateForm from "../../activar/activate-form";
export default function DriverActivation(){return <><DriverHeader/><main className="driverMain"><section className="driverCard driverLogin"><h1>Activar cuenta</h1><ActivateForm siteKey={process.env.TURNSTILE_SITE_KEY} driver/><Link className="driverTextLink" href="/conductor/inicio">Volver al inicio de sesión</Link></section></main></>}

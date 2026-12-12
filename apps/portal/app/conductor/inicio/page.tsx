import Link from "next/link";
import { getSession } from "../../../lib/api";
import LoginForm from "../../login-form";
import DriverHeader from "../driver-header";
import TripView from "./trip-view";
export default async function DriverHome(){
 const session=await getSession().catch(()=>null);
 const isDriver=session?.roles.includes("Driver");
 return <><DriverHeader authenticated={!!session} name={isDriver?session?.name:undefined}/><main className="driverMain">
 {isDriver?<TripView/>:session?<section className="driverCard"><h1>Acceso de conductores</h1><p>Esta cuenta no está habilitada para conducir.</p><Link className="driverPrimary" href="/dashboard">Ir al portal</Link></section>:<section className="driverCard driverLogin"><h1>Inicia sesión</h1><LoginForm siteKey={process.env.TURNSTILE_SITE_KEY}/><Link className="driverTextLink" href="/conductor/activar">Activar cuenta</Link></section>}
 </main></>;
}

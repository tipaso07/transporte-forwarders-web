import Link from "next/link";
import { redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import DriverHeader from "../driver-header";
import PasswordForm from "../../(private)/contrasena/password-form";
export default async function DriverPassword(){const session=await getSession().catch(()=>null);if(!session?.roles.includes("Driver"))redirect("/conductor/inicio");return <><DriverHeader authenticated name={session.name}/><main className="driverMain"><PasswordForm driver destination="/conductor/inicio"/><Link className="driverTextLink" href="/conductor/inicio">Volver al viaje</Link></main></>}

import { notFound,redirect } from "next/navigation";
import { getSession } from "../../../lib/api";
import DriverManager from "./driver-manager";
export default async function Drivers(){const session=await getSession().catch(()=>null);if(!session)redirect("/");if(!session.roles.some(r=>r==="Operations"||r==="Administrator"))notFound();return <DriverManager/>}

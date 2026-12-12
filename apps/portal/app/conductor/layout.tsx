import type { Metadata, Viewport } from "next";
import PwaRegistration from "./pwa-registration";
export const metadata:Metadata={title:"Conductor | Transporte Forwarders",description:"Viajes asignados a conductores.",manifest:"/conductor/manifest.webmanifest",appleWebApp:{capable:true,title:"TF Conductor",statusBarStyle:"default"},icons:{apple:"/conductor/icon-180.png",icon:"/conductor/icon-192.png"}};
export const viewport:Viewport={themeColor:"#09034d"};
export default function DriverLayout({children}:{children:React.ReactNode}){return <div className="driverApp">{children}<PwaRegistration/></div>}

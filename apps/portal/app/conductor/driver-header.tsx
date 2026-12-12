import Image from "next/image";
import logo from "../../../web/app/logo-alt.png";
import Logout from "../(private)/logout";
export default function DriverHeader({authenticated=false,name}:{authenticated?:boolean;name?:string}){return <header className="driverHeader"><div className="driverWordmark"><Image src={logo} alt="Transporte Forwarders" priority/></div><span className="driverHeaderName">{name?.trim()||"Conductor"}</span>{authenticated&&<Logout destination="/conductor/inicio"/>}</header>}

import Image from "next/image";
import logo from "../../../web/app/logo-alt.png";
import Logout from "../(private)/logout";
export default function DriverHeader({authenticated=false}:{authenticated?:boolean}){return <header className="driverHeader"><div className="driverWordmark"><Image src={logo} alt="Transporte Forwarders" priority/></div><span>Conductor</span>{authenticated&&<Logout destination="/conductor/inicio"/>}</header>}

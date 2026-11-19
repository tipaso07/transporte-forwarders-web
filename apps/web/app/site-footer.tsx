import Image from "next/image";
import Link from "next/link";
import logo from "./logo.png";

export default function SiteFooter() {
  return (
    <footer id="contacto">
      <div><Image src={logo} alt="Transporte Forwarders" /><p>Transporte de carga y soluciones logísticas en Perú y Bolivia.</p></div>
      <div className="footerContact"><a href="mailto:gabriela.reyes@transfwd.pe">gabriela.reyes@transfwd.pe</a><a href="tel:+51976229234">+51 976 229 234</a></div>
      <div className="footerLinks"><Link href="/#nosotros">Nosotros</Link><Link href="/#servicios">Servicios</Link><Link href="/#flota">Flota</Link><Link href="/#cobertura">Cobertura</Link><Link href="/contacto">Contacto</Link></div>
      <small>© {new Date().getFullYear()} Transporte Forwarders S.A.C. Todos los derechos reservados.</small>
    </footer>
  );
}

import Image from "next/image";
import Link from "next/link";
import logoAlt from "./logo-alt.png";

export default function SiteFooter() {
  return (
    <footer id="contacto">
      <div className="footerTop">
        <div className="footerBrand"><span className="footerLogoCrop"><Image src={logoAlt} alt="Transporte Forwarders S.A.C." /></span><p>Transporte terrestre y soluciones logísticas para operaciones empresariales.</p></div>
        <div className="footerContact"><a href="mailto:gabriela.reyes@transfwd.pe">gabriela.reyes@transfwd.pe</a><a href="tel:+51976229234">+51 976 229 234</a></div>
        <nav className="footerLinks" aria-label="Navegación del pie de página"><Link href="/#nosotros">Nosotros</Link><Link href="/#servicios">Servicios</Link><Link href="/#flota">Flota</Link><Link href="/#cobertura">Cobertura</Link><Link href="/contacto">Contacto</Link></nav>
      </div>
      <small>© {new Date().getFullYear()} Transporte Forwarders S.A.C. Todos los derechos reservados.</small>
    </footer>
  );
}

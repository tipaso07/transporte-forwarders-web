import Image from "next/image";
import logoAlt from "./logo-alt.png";

export default function SiteFooter() {
  return (
    <footer id="contacto">
      <div className="footerTop">
        <div className="footerBrand"><span className="footerLogoCrop"><Image src={logoAlt} alt="Transporte Forwarders S.A.C." /></span><p>Transporte terrestre y soluciones logísticas para operaciones empresariales.</p></div>
        <div className="footerContact"><a href="mailto:gabriela.reyes@transfwd.pe">gabriela.reyes@transfwd.pe</a><a href="tel:+51976229234">+51 976 229 234</a></div>
        <div className="footerSocial" aria-label="Redes sociales próximamente">
          <span title="LinkedIn"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6.3 8.2H3.2V21h3.1V8.2ZM4.7 3A1.8 1.8 0 1 0 4.7 6.6 1.8 1.8 0 0 0 4.7 3ZM21 13.7c0-3.8-2-5.6-4.7-5.6-2.2 0-3.1 1.2-3.7 2v-1.8H9.5V21h3.1v-6.3c0-1.7.3-3.3 2.4-3.3 2 0 2.1 1.9 2.1 3.4V21h3.1v-7.3Z" /></svg><span className="srOnly">LinkedIn próximamente</span></span>
          <span title="Facebook"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M13.7 21v-8h2.7l.4-3h-3.1V8.1c0-.9.3-1.5 1.6-1.5H17V4a22.4 22.4 0 0 0-2.5-.1c-2.5 0-4.2 1.5-4.2 4.3V10H7.5v3h2.8v8h3.4Z" /></svg><span className="srOnly">Facebook próximamente</span></span>
          <span title="Instagram"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3.4" y="3.4" width="17.2" height="17.2" rx="4.6" /><circle cx="12" cy="12" r="4" /><circle cx="17.7" cy="6.6" r=".9" fill="currentColor" stroke="none" /></svg><span className="srOnly">Instagram próximamente</span></span>
        </div>
      </div>
      <small>© {new Date().getFullYear()} Transporte Forwarders S.A.C. Todos los derechos reservados.</small>
    </footer>
  );
}

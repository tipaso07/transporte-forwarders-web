"use client";

import type { FormEvent } from "react";

type QuoteSectionProps = {
  page?: boolean;
};

const QUOTE_RECIPIENT = "gabriela.reyes@transfwd.pe";

export default function QuoteSection({ page = false }: QuoteSectionProps) {
  function prepareQuote(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    const value = (field: string) => String(data.get(field) ?? "").trim();
    const subject = "Solicitud de cotización - Transporte Forwarders";
    const body = [
      "Hola, solicito una cotización de transporte.",
      "",
      "Nombre o empresa: " + value("name"),
      "Correo o teléfono: " + value("contact"),
      "Origen y destino: " + value("route"),
      "Detalles del servicio: " + value("details"),
    ].join("\r\n");
    window.location.href = "mailto:" + QUOTE_RECIPIENT
      + "?subject=" + encodeURIComponent(subject)
      + "&body=" + encodeURIComponent(body);
  }

  return (
    <section className={`quote${page ? " quotePage" : ""}`} id="cotiza">
      <div>
        <h2>{page ? "Hablemos de tu próxima operación" : "Cotiza tu servicio"}</h2>
        <p>Compártenos los datos principales del servicio para que el equipo comercial pueda evaluar tu requerimiento.</p>
      </div>
      <form onSubmit={prepareQuote}>
        <label>Nombre o empresa<input name="name" placeholder="Ej. Empresa S.A.C." required maxLength={120} /></label>
        <label>Correo o teléfono<input name="contact" placeholder="Datos de contacto" required maxLength={160} /></label>
        <label>Origen y destino<input name="route" placeholder="Ej. Callao — Arequipa" required maxLength={180} /></label>
        <label>Detalles del servicio<textarea name="details" rows={3} placeholder="Tipo de carga, peso, fecha y requisitos" required maxLength={1200} /></label>
        <button type="submit" aria-describedby="quote-mail-note">Enviar solicitud</button>
        <p className="quoteMailNote" id="quote-mail-note">Se abrirá tu aplicación de correo para que puedas revisar y enviar la solicitud.</p>
      </form>
    </section>
  );
}
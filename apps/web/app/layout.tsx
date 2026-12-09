import type { Metadata, Viewport } from "next";
import { Poppins, Anton, Inter } from "next/font/google";
import Assistant from "./assistant";
import SiteFooter from "./site-footer";
import SiteHeader from "./site-header";
import "./globals.css";

const poppins = Poppins({
  variable: "--font-poppins",
  subsets: ["latin"],
  weight: ["400", "500", "600", "700", "800"],
  display: "swap",
});
const anton = Anton({ variable: "--font-brochure-heading", subsets: ["latin"], weight: "400", display: "swap" });
const inter = Inter({ variable: "--font-brochure-body", subsets: ["latin"], display: "swap" });

export const viewport: Viewport = { viewportFit: "cover" };

export const metadata: Metadata = {
  metadataBase: new URL("https://transportefwd.pe"),
  title: "Transporte Forwarders | Logística y transporte de carga",
  description: "Transporte de carga, contenedores y distribución en Lima, provincias y rutas entre Perú y Bolivia.",
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html
      lang="es"
      className={`${poppins.variable} ${anton.variable} ${inter.variable} h-full antialiased`}
    >
      <body className="min-h-full flex flex-col">
        <SiteHeader />
        {children}
        <SiteFooter />
        <Assistant />
      </body>
    </html>
  );
}

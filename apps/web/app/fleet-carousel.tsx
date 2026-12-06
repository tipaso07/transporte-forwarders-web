"use client";

import Image from "next/image";
import { useState } from "react";

type FleetItem = { model: string; capacity: string; volume: string; image: string; style: string };

export default function FleetCarousel({ vehicles }: { vehicles: FleetItem[] }) {
  const [page, setPage] = useState(0);
  const [touchStart, setTouchStart] = useState<number | null>(null);
  const pages = Array.from({ length: Math.ceil(vehicles.length / 3) }, (_, index) => vehicles.slice(index * 3, index * 3 + 3));
  const moveTo = (next: number) => setPage(Math.max(0, Math.min(pages.length - 1, next)));

  return (
    <div className="fleetCarousel">
      <div className="fleetCarouselControls" aria-label="Navegación de flota">
        <span>{String(page + 1).padStart(2, "0")} <i /> {String(pages.length).padStart(2, "0")}</span>
        <div>
          <button type="button" onClick={() => moveTo(page - 1)} disabled={page === 0} aria-label="Ver modelos anteriores">←</button>
          <button type="button" onClick={() => moveTo(page + 1)} disabled={page === pages.length - 1} aria-label="Ver más modelos">→</button>
        </div>
      </div>
      <div className="fleetViewport" onTouchStart={(event) => setTouchStart(event.touches[0].clientX)} onTouchEnd={(event) => {
        if (touchStart === null) return;
        const movement = event.changedTouches[0].clientX - touchStart;
        if (Math.abs(movement) > 45) moveTo(page + (movement < 0 ? 1 : -1));
        setTouchStart(null);
      }}>
        <div className="fleetTrack" style={{ transform: `translateX(-${page * 100}%)` }}>
          {pages.map((group, index) => (
            <div className="fleetGrid" key={index} aria-hidden={page !== index}>
              {group.map((vehicle) => (
                <article className={`fleetCard ${vehicle.style ? `fleetCard--${vehicle.style}` : ""}`} key={vehicle.model}>
                  <div className="vehiclePhoto"><Image src={vehicle.image} alt={`Imagen referencial de ${vehicle.model}`} fill sizes="(max-width: 900px) 100vw, 33vw" /></div>
                  <div className="fleetInfo"><h3>{vehicle.model}</h3><dl><div><dt>Carga máxima</dt><dd>{vehicle.capacity}</dd></div><div><dt>Volumen</dt><dd>{vehicle.volume}</dd></div></dl></div>
                </article>
              ))}
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

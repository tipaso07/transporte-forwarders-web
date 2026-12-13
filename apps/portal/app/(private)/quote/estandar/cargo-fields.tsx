"use client";

import { useId } from "react";
import { additionalServices, cargoTypes, type CargoLine } from "./cargo";

type Change = (id: number, patch: Partial<CargoLine>) => void;

export function CargoFields({ line, index, removable, change, remove }: {
  line: CargoLine; index: number; removable: boolean; change: Change; remove: (id: number) => void;
}) {
  const id = useId();
  return <fieldset className="cargoLine" aria-labelledby={id}>
    <div className="panelHeading">
      <h3 id={id}>Grupo de bultos {index + 1}</h3>
      <div className="cargoLineActions">
        <label className="cargoCheck"><input type="checkbox" checked={line.stackable}
          onChange={event => change(line.id, { stackable: event.target.checked })} />Apilable</label>
        {removable && <button className="quoteClear" type="button" onClick={() => remove(line.id)} aria-label={`Quitar grupo de bultos ${index + 1}`}>Quitar</button>}
      </div>
    </div>
    <div className="cargoGrid">
      <label>Cantidad<input type="number" min="1" step="1" max="100000" required value={line.quantity}
        onChange={event => change(line.id, { quantity: event.target.value })} /></label>
      <label>Embalaje<select value={line.type} onChange={event => change(line.id, { type: event.target.value })}>
        {cargoTypes.map(type => <option key={type}>{type}</option>)}
      </select></label>
      <label className="cargoGoods">Mercancía<input required maxLength={45} value={line.goods}
        onChange={event => change(line.id, { goods: event.target.value })} /></label>
      <label>Calcular peso<select value={line.weightMode} onChange={event => change(line.id, { weightMode: event.target.value === "unit" ? "unit" : "total" })}>
        <option value="total">Por grupo</option><option value="unit">Por bulto</option>
      </select></label>
      <label>{line.weightMode === "total" ? "Peso del grupo (kg)" : "Peso por bulto (kg)"}
        <input type="number" min="0.01" max="100000" step="0.01" required value={line.weight}
          onChange={event => change(line.id, { weight: event.target.value })} /></label>
      <label>Calcular volumen<select value={line.volumeMode} onChange={event => change(line.id, { volumeMode: event.target.value === "dimensions" ? "dimensions" : "total" })}>
        <option value="total">Volumen del grupo</option><option value="dimensions">Medidas por bulto</option>
      </select></label>
      {line.volumeMode === "total" ? <label>Volumen del grupo (m³)
        <input type="number" min="0.001" max="1000" step="0.001" required value={line.volume}
          onChange={event => change(line.id, { volume: event.target.value })} /></label>
        : <>{([["length", "Largo"], ["width", "Ancho"], ["height", "Alto"]] as const).map(([key, label]) =>
          <label key={key}>{label} por bulto (cm)<input type="number" min="0.1" max="2000" step="0.1" required value={line[key]}
            onChange={event => change(line.id, { [key]: event.target.value })} /></label>)}</>}
    </div>
  </fieldset>;
}

export function CargoServices() {
  return <details className="cargoServices">
    <summary>Servicios adicionales</summary>
    <div className="cargoServicesGrid">
      {([["originServices", "En el recojo"], ["destinationServices", "En la entrega"]] as const).map(([field, label]) =>
        <fieldset key={field}><legend>{label}</legend>
          {additionalServices.map(service => <label className="cargoCheck" key={service}><input type="checkbox" name={field} value={service} />{service}</label>)}
        </fieldset>)}
    </div>
    <p className="fieldHint">Los servicios adicionales requieren confirmación de Operaciones.</p>
  </details>;
}

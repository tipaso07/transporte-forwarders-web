export const cargoTypes = ["Palé", "Caja", "Saco", "Tambor", "Otro bulto"] as const;
export const additionalServices = ["Plataforma elevadora", "Acceso restringido", "Zona residencial", "Carga o descarga asistida"] as const;
export const maxCargoLines = 5;
export const maxDescriptionLength = 500;

export type CargoLine = {
  id: number; quantity: string; type: string; goods: string; weight: string;
  weightMode: "total" | "unit"; volumeMode: "total" | "dimensions";
  volume: string; length: string; width: string; height: string; stackable: boolean;
};

export function newCargoLine(id: number): CargoLine {
  return { id, quantity: "", type: cargoTypes[0], goods: "", weight: "", weightMode: "total",
    volumeMode: "total", volume: "", length: "", width: "", height: "", stackable: false };
}

export function measureCargo(line: CargoLine) {
  const quantity = Number(line.quantity);
  if (!Number.isInteger(quantity) || quantity < 1) return null;
  const weight = Number(line.weight) * (line.weightMode === "unit" ? quantity : 1);
  const dimensions = [line.length, line.width, line.height].map(Number);
  const volume = line.volumeMode === "total" ? Number(line.volume) :
    dimensions.every(dimension => dimension > 0) ? dimensions.reduce((a, b) => a * b, quantity) / 1_000_000 : 0;
  if (!Number.isFinite(weight) || !Number.isFinite(volume) || weight <= 0 || volume <= 0) return null;
  return { quantity, weight, volume };
}

export function cargoTotals(lines: CargoLine[]) {
  let quantity = 0;
  let weight = 0;
  let volume = 0;
  for (const line of lines) {
    const measured = measureCargo(line);
    if (!measured) return null;
    quantity += measured.quantity;
    weight += measured.weight;
    volume += measured.volume;
  }
  return { quantity, weight: Number(weight.toFixed(2)), volume: Number(volume.toFixed(3)) };
}

export function cargoDescription(lines: CargoLine[], form: FormData) {
  const descriptions = lines.map(line => {
    const measured = measureCargo(line);
    const dimensions = line.volumeMode === "dimensions" ? `, ${line.length}×${line.width}×${line.height} cm c/u` : "";
    return `${line.quantity} · ${line.type} · ${line.goods.trim()}: ${measured?.weight.toFixed(2)} kg, ${measured?.volume.toFixed(3)} m³${dimensions}, ${line.stackable ? "apilable" : "no apilable"}.`;
  });
  for (const [field, label] of [["originServices", "Recojo"], ["destinationServices", "Entrega"]]) {
    const services = form.getAll(field);
    if (services.length) descriptions.push(`${label}: ${services.join(", ")}.`);
  }
  const instructions = String(form.get("description") ?? "").trim();
  if (instructions) descriptions.push(instructions);
  return descriptions.join("\n");
}

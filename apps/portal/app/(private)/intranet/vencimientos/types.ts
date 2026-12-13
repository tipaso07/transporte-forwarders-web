export const kinds = {
  soat: "SOAT",
  inspection: "Revisión técnica",
  license: "Licencia de conducir",
} as const;

export type Kind = keyof typeof kinds;
export type Row = { subjectId: string; label: string; currentId: string | null; expiresOn: string | null };
export type Records = { today: string; items: Row[]; hasMore: boolean };
export type History = {
  subject: Row;
  items: { documentNumber: string; licenseCategory: string | null; expiresOn: string; recordedAt: string; isCurrent: boolean }[];
  hasMore: boolean;
};
export const compliancePath = "/intranet/vencimientos";

const dateFormat = new Intl.DateTimeFormat("es-PE", { dateStyle: "short", timeZone: "UTC" });
const recordedFormat = new Intl.DateTimeFormat("es-PE", { dateStyle: "short", timeStyle: "short", timeZone: "America/Lima" });
export function expiryDate(value: string) {
  return dateFormat.format(new Date(value + "T00:00:00Z"));
}
export function recordedDate(value: string) {
  return recordedFormat.format(new Date(value));
}

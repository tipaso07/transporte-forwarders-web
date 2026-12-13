import { redirectLegacyWorkspace } from "../../../lib/workspace-access";

export default function LegacyQuote() {
  return redirectLegacyWorkspace("cotizaciones/estandar", "commercial");
}

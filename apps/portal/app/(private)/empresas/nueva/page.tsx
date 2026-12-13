import { redirectLegacyWorkspace } from "../../../../lib/workspace-access";

export default async function LegacyPage() {
  return redirectLegacyWorkspace("empresas/nueva", "administrator");
}

import { requireWorkspacePage } from "../../../lib/workspace-access";
import View from "../dashboard/view";
import ComplianceAlerts from "./vencimientos/alerts";

export default async function Page() {
  await requireWorkspacePage("intranet", "workspace");
  return <><View /><ComplianceAlerts /></>;
}

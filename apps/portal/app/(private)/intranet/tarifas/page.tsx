import { requireWorkspacePage } from "../../../../lib/workspace-access";
import View from "../../tarifas/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "operations");
  return <View />;
}

import { requireWorkspacePage } from "../../../../lib/workspace-access";
import View from "../../empresas/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "administrator");
  return <View />;
}

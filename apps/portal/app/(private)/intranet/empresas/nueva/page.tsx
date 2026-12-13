import { requireWorkspacePage } from "../../../../../lib/workspace-access";
import View from "../../../empresas/nueva/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "administrator");
  return <View />;
}

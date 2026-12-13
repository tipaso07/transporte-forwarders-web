import { requireWorkspacePage } from "../../../lib/workspace-access";
import View from "../dashboard/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "workspace");
  return <View />;
}

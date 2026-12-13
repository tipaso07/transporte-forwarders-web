import { requireWorkspacePage } from "../../../../lib/workspace-access";
import View from "../../conductores/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "staff");
  return <View />;
}

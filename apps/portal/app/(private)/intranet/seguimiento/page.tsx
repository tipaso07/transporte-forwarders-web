import { requireWorkspacePage } from "../../../../lib/workspace-access";
import View from "../../tracking/view";

export default async function Page() {
  await requireWorkspacePage("intranet", "commercial");
  return <View />;
}

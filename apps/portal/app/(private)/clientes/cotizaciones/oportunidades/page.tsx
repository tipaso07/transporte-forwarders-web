import { requireWorkspacePage } from "../../../../../lib/workspace-access";
import View from "../../../quote/oportunidades/view";

export default async function Page() {
  await requireWorkspacePage("clientes", "commercial");
  return <View />;
}

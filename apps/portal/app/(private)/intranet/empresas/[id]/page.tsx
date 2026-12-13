import { requireWorkspacePage } from "../../../../../lib/workspace-access";
import View from "../../../empresas/[id]/view";

export default async function Page({ params }: { params: Promise<{ id: string }> }) {
  await requireWorkspacePage("intranet", "administrator");
  return <View params={params} />;
}

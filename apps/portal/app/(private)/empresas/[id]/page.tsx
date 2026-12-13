import { notFound } from "next/navigation";
import { redirectLegacyWorkspace } from "../../../../lib/workspace-access";

export default async function LegacyPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  if (!/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id)) return notFound();
  return redirectLegacyWorkspace("empresas/" + id, "administrator");
}

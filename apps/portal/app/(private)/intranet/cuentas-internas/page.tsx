import Link from "next/link";
import { privateApi } from "../../../../lib/api";
import { requireWorkspacePage } from "../../../../lib/workspace-access";
import StaffAccounts, { type StaffAccount } from "./staff-accounts";

export default async function Page({ searchParams }: { searchParams: Promise<{ page?: string }> }) {
  const session = await requireWorkspacePage("intranet", "administrator");
  const requestedPage = Number((await searchParams).page ?? 1);
  const page = Number.isInteger(requestedPage) && requestedPage > 0 ? Math.min(requestedPage, 10000) : 1;
  const response = await privateApi("/api/v1/auth/staff-accounts?page=" + page).catch(() => null);
  const result = response?.ok ? await response.json() as { items: StaffAccount[]; hasMore: boolean } : null;

  return <section className="appPanel fleetTable">
    {result ? <>
      <StaffAccounts key={page} items={result.items} currentUserId={session.id} />
      {(page > 1 || result.hasMore) && <nav className="fleetPagination" aria-label="Páginas de cuentas internas">
        {page > 1 && <Link className="textAction" href={"?page=" + (page - 1)}>Anterior</Link>}
        <span>Página {page}</span>
        {result.hasMore && page < 10000 && <Link className="textAction" href={"?page=" + (page + 1)}>Siguiente</Link>}
      </nav>}
    </> : <p role="alert">{response?.status === 403
      ? "Para gestionar cuentas internas, inicia sesión con tu autenticador o un código de respaldo."
      : "No se pudieron cargar las cuentas internas."}</p>}
  </section>;
}

"use server";

import { revalidatePath } from "next/cache";
import { cookies } from "next/headers";
import { apiOrigin, cookieName, getSession, portalOrigin } from "../../../../lib/api";
import { canOpenWorkspacePage } from "../../../../lib/workspace";
import { compliancePath, kinds } from "./types";

export type FormState = { message: string; saved?: boolean };

export async function recordDocument(_: FormState, form: FormData): Promise<FormState> {
  const session = await getSession().catch(() => null);
  const kind = String(form.get("kind") ?? "");
  if (!Object.hasOwn(kinds, kind) || !session ||
      !canOpenWorkspacePage(session, "intranet", kind === "license" ? "staff" : "operations")) {
    return { message: "No tienes permiso para registrar este documento." };
  }

  const cookie = (await cookies()).get(cookieName());
  if (!cookie) return { message: "Tu sesión terminó. Vuelve a iniciar sesión." };

  const subjectId = String(form.get("subjectId") ?? "");
  const currentId = String(form.get("currentId") ?? "") || null;
  const documentNumber = String(form.get("documentNumber") ?? "").trim();
  const licenseCategory = String(form.get("licenseCategory") ?? "").trim() || null;
  const expiresOn = String(form.get("expiresOn") ?? "");
  const guid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;
  if (!guid.test(subjectId) || (currentId && !guid.test(currentId)) || !documentNumber || documentNumber.length > 60 ||
      (licenseCategory && licenseCategory.length > 20) || !/^\d{4}-\d{2}-\d{2}$/.test(expiresOn)) {
    return { message: "Revisa los datos del documento." };
  }

  try {
    const result = await fetch(apiOrigin() + "/api/v1/compliance/records", {
      method: "POST",
      headers: {
        cookie: cookie.name + "=" + cookie.value, origin: portalOrigin(),
        "x-tf-request": "portal", "content-type": "application/json",
      },
      body: JSON.stringify({ subjectId, currentId, kind, documentNumber, licenseCategory, expiresOn }),
      cache: "no-store", redirect: "error", signal: AbortSignal.timeout(10000),
    });
    if (result.ok) {
      revalidatePath(compliancePath);
      revalidatePath("/intranet");
      return { saved: true, message: "Documento guardado." };
    }
    if (result.status === 409) return { message: "El documento cambió. Actualiza la página antes de guardar." };
    if (result.status === 404) return { message: "La unidad o el conductor ya no está activo." };
    if (result.status === 401 || result.status === 403) return { message: "Tu sesión no permite registrar este documento." };
    if (result.status === 400) return { message: "Revisa el número, la categoría y la fecha de vencimiento." };
    if (result.status === 429) return { message: "Espera un momento antes de guardar de nuevo." };
  } catch {
    return { message: "No se pudo conectar con el portal." };
  }
  return { message: "No se pudo guardar el documento." };
}

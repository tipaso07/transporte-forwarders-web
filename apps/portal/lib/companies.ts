import "server-only";
import { cookies } from "next/headers";
import { apiOrigin,cookieName } from "./api";
export type Company={id:string;name:string;countryCode:string;taxId:string;isActive:boolean};
export type Member={id:string;fullName:string;email:string;role:string;active:boolean};
async function request<T>(path:string):Promise<T> {
 const cookie=(await cookies()).get(cookieName());if(!cookie)throw new Error("Session unavailable");
 const response=await fetch(apiOrigin()+path,{headers:{cookie:cookie.name+"="+cookie.value},cache:"no-store",redirect:"error",signal:AbortSignal.timeout(10000)});
 if(!response.ok)throw new Error("Request unavailable");
 return response.json() as Promise<T>;
}
export function listCompanies(){return request<{items:Company[];hasMore:boolean}>("/api/v1/companies/")}
export function listMembers(companyId:string){return request<Member[]>("/api/v1/companies/"+encodeURIComponent(companyId)+"/members")}
import { NextRequest } from "next/server";
import { apiOrigin,cookieName,portalOrigin } from "../../../../../lib/api";
export async function POST(req:NextRequest,ctx:{params:Promise<{id:string;resource:string}>}){
 const {id,resource}=await ctx.params;if(!/^[0-9a-f-]{36}$/i.test(id)||!["invitations","membership-status"].includes(resource))return new Response(null,{status:404});
 const cookie=req.cookies.get(cookieName());if(!cookie)return new Response(null,{status:401});
 if(req.headers.get("origin")!==portalOrigin()||req.headers.get("sec-fetch-site")==="cross-site"||req.headers.get("x-tf-request")!=="portal")return new Response(null,{status:403});
 if(!req.headers.get("content-type")?.toLowerCase().startsWith("application/json"))return new Response(null,{status:415});
 try{const reader=req.body?.getReader();if(!reader)return new Response(null,{status:400});let body="",size=0;const decoder=new TextDecoder();
 while(true){const r=await reader.read();if(r.done)break;size+=r.value.byteLength;if(size>4096){await reader.cancel();return new Response(null,{status:413})}body+=decoder.decode(r.value,{stream:true})}body+=decoder.decode();
 const result=await fetch(apiOrigin()+"/api/v1/companies/"+encodeURIComponent(id)+"/"+resource,{method:"POST",headers:{cookie:cookie.name+"="+cookie.value,origin:portalOrigin(),"x-tf-request":"portal","content-type":"application/json",accept:"application/json"},body,cache:"no-store",redirect:"error",signal:AbortSignal.timeout(10000)});
 if(result.status>=500)return Response.json({message:"Servicio no disponible."},{status:503,headers:{"cache-control":"no-store"}});
 return new Response(result.body,{status:result.status,headers:{"cache-control":"no-store","content-type":"application/json"}});
 }catch{return Response.json({message:"No se pudo conectar."},{status:503,headers:{"cache-control":"no-store"}})}
}

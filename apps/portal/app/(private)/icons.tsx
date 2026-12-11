import type { ReactNode } from "react";
export type IconName = "home"|"quote"|"tracking"|"truck"|"company"|"users"|"shield"|"user"|"logout"|"settings"|"key"|"chevron"|"menu"|"close"|"arrow";
const paths:Record<IconName,ReactNode> = {
  home:<><path d="m3 10 9-7 9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1z"/></>,
  quote:<><rect x="5" y="3" width="14" height="18" rx="2"/><path d="M9 7h6M9 11h6M9 15h3"/><path d="M15 15v3m-1.5-1.5h3"/></>,
  tracking:<><path d="M8 7h8a3 3 0 0 1 0 6h-8a3 3 0 0 0 0 6h8"/><circle cx="5" cy="7" r="2"/><circle cx="19" cy="19" r="2"/></>,
  truck:<><path d="M3 5h12v13H3zM15 10h4l3 4v4h-7"/><circle cx="8" cy="19" r="2"/><circle cx="18" cy="19" r="2"/></>,
  company:<><path d="M4 21V4h12v17m0-12h4v12M2 21h20M8 8h4M8 12h4M8 16h4"/></>,
  users:<><circle cx="9" cy="8" r="3"/><path d="M3 20v-3a6 6 0 0 1 12 0v3M16 5a3 3 0 0 1 0 6m2 3a5 5 0 0 1 3 5v1"/></>,
  shield:<><path d="m12 3 8 3v6c0 5-4 8-8 10-4-2-8-5-8-10V6z"/><path d="m9 12 2 2 4-4"/></>,
  user:<><circle cx="12" cy="8" r="4"/><path d="M4 21v-2a8 8 0 0 1 16 0v2"/></>,
  logout:<><path d="M10 4H5a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h5M13 7l5 5-5 5m5-5H8"/></>,
  settings:<><circle cx="12" cy="12" r="3"/><path d="M12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10 2 2M19 5l-2 2M7 17l-2 2"/></>,
  key:<><circle cx="8" cy="9" r="5"/><path d="m12 13 8 8m-4-4 3-3m-6 0 3-3"/></>,
  chevron:<path d="m9 6 6 6-6 6"/>,
  menu:<path d="M4 6h16M4 12h16M4 18h16"/>,
  close:<path d="m6 6 12 12M18 6 6 18"/>,
  arrow:<path d="M4 12h15m-6-6 6 6-6 6"/>,
};
export function Icon({name, className}: {name:IconName;className?:string}) { return <svg className={className} viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>; }
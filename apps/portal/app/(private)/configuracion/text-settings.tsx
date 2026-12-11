"use client";
import { useSyncExternalStore } from "react";
const EVENT = "tf-portal-font-change";
const KEY = "tf.portal.text-size";
type Size = "compact" | "normal" | "large";
const sizes: Size[] = ["compact", "normal", "large"];
function subscribe(cb: () => void) {
  window.addEventListener(EVENT, cb);
  window.addEventListener("storage", cb);
  return () => { window.removeEventListener(EVENT, cb); window.removeEventListener("storage", cb); };
}
function get(): Size {
  let value: string | null;
  try { value = localStorage.getItem(KEY); }
  catch { value = document.documentElement.getAttribute("data-portal-size"); }
  return value === "compact" || value === "large" ? value : "normal";
}
function choose(size: Size) {
  try { localStorage.setItem(KEY, size); } catch {}
  document.documentElement.setAttribute("data-portal-size", size);
  window.dispatchEvent(new Event(EVENT));
}
function useSize(): Size { return useSyncExternalStore<Size>(subscribe, get, () => "normal"); }

export function TextSizeToolbar() {
  const size = useSize();
  const index = sizes.indexOf(size);
  return <div className="textSizeToolbar" role="group" aria-label="Tamaño del texto">
    <button type="button" className="fontDecrease" aria-label="Reducir tamaño del texto" title="Reducir tamaño del texto" disabled={index === 0} onClick={() => choose(sizes[index - 1])}>a</button>
    <button type="button" className="fontIncrease" aria-label="Aumentar tamaño del texto" title="Aumentar tamaño del texto" disabled={index === sizes.length - 1} onClick={() => choose(sizes[index + 1])}>A</button>
    <button type="button" className="fontRestore" aria-label="Restaurar tamaño del texto" title="Restaurar tamaño del texto" onClick={() => choose("normal")}><svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M9 3 4 8l5 5M4 8h9a7 7 0 1 1-6.4 9.8"/></svg></button>
    <span className="sr-only" aria-live="polite">{size === "compact" ? "90 %" : size === "large" ? "115 %" : "100 %"}</span>
  </div>;
}

export default function TextSettings() {
  const size = useSize();
  return <section className="appPanel settingsPanel"><h2>Tamaño del texto</h2><div className="settingsTextPreview"><TextSizeToolbar/><span>{size === "compact" ? "90 %" : size === "large" ? "115 %" : "100 %"}</span></div><p className="fieldHint">La preferencia se guarda en este navegador.</p></section>;
}

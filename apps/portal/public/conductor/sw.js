const CACHE = "tf-driver-offline-v1";
const OFFLINE = "/conductor/offline.html";
self.addEventListener("install", event => {
  event.waitUntil(caches.open(CACHE).then(cache => cache.add(OFFLINE)));
  self.skipWaiting();
});
self.addEventListener("activate", event => {
  event.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(key => key.startsWith("tf-driver-offline-") && key !== CACHE).map(key => caches.delete(key)))).then(() => self.clients.claim()));
});
self.addEventListener("fetch", event => {
  const url = new URL(event.request.url);
  // Only handle same-origin navigations under the driver scope. Never cache private data, credentials or API responses.
  if (event.request.mode === "navigate" && url.origin === self.location.origin && url.pathname.startsWith("/conductor/")) {
    event.respondWith(fetch(event.request).catch(() => caches.match(OFFLINE).then(response => response || new Response("Sin conexión. Vuelve a intentarlo.", { status: 503 }))));
  }
});

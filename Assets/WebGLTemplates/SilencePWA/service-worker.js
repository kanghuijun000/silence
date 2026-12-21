const CACHE_NAME = "silence-webgl-shell-v3";
const SHELL = ["./", "./manifest.webmanifest", "./icon.svg", "./icon-192.png", "./icon-512.png"];
const SHELL_URL = new URL("./", self.registration.scope).href;

self.addEventListener("install", event => {
  event.waitUntil(caches.open(CACHE_NAME).then(cache => cache.addAll(SHELL)));
  self.skipWaiting();
});

self.addEventListener("activate", event => {
  event.waitUntil(
    caches.keys().then(keys => Promise.all(
      keys.filter(key => key.startsWith("silence-webgl-") && key !== CACHE_NAME)
        .map(key => caches.delete(key))
    ))
  );
  self.clients.claim();
});

self.addEventListener("fetch", event => {
  const request = event.request;
  const url = new URL(request.url);
  if (request.method !== "GET" || url.origin !== self.location.origin) return;

  // Unity WebGL data, framework and wasm files can be very large. Keep them
  // network-only so Cache Storage quota failures cannot interrupt game loading.
  const isShellAsset = url.pathname.endsWith("/manifest.webmanifest") ||
    url.pathname.endsWith("/icon.svg") ||
    url.pathname.endsWith("/icon-192.png") ||
    url.pathname.endsWith("/icon-512.png");

  if (request.mode === "navigate") {
    event.respondWith(
      fetch(request).then(response => {
        if (response && response.ok) {
          const copy = response.clone();
          caches.open(CACHE_NAME).then(cache => cache.put(SHELL_URL, copy)).catch(() => {});
        }
        return response;
      }).catch(() => caches.match(SHELL_URL))
    );
    return;
  }

  if (isShellAsset) {
    event.respondWith(
      caches.match(request).then(cached => cached || fetch(request))
    );
  }
});

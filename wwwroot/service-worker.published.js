// Rep City offline support (published build).
// Caches the whole app on install so it opens and works with no signal.
// Workout data lives in localStorage, so logging works offline too; GitHub sync catches up when you're back online.

self.importScripts('./service-worker-assets.js');

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const fontCacheName = 'repcity-fonts';
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff2?$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
const offlineAssetsExclude = [/^service-worker\.js$/];

// Everything is relative to where this worker lives, so it works under a GitHub Pages sub-path (/RepoName/).
const baseUrl = new URL('./', self.location.href);
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, baseUrl).href);

self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('message', event => {
    if (event.data === 'skipWaiting') self.skipWaiting();
});

self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET') return;
    const url = new URL(request.url);

    if (url.origin === 'https://fonts.googleapis.com' || url.origin === 'https://fonts.gstatic.com') {
        event.respondWith(fromFontCache(request));
        return;
    }

    // Other sites (e.g. the GitHub API for sync) are never cached.
    if (url.origin !== self.location.origin) return;

    event.respondWith(fromAppCache(request));
});

async function onInstall() {
    const requests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        // index.html is edited after the build (base href for GitHub Pages), so its hash no longer matches: skip the integrity check for HTML.
        .map(asset => /\.html$/.test(asset.url)
            ? new Request(new URL(asset.url, baseUrl), { cache: 'no-cache' })
            : new Request(new URL(asset.url, baseUrl), { integrity: asset.hash, cache: 'no-cache' }));

    const cache = await caches.open(cacheName);
    await cache.addAll(requests);
}

async function onActivate() {
    const keys = await caches.keys();
    await Promise.all(keys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
    await self.clients.claim();
}

async function fromAppCache(request) {
    // Navigations (e.g. opening /RepoName/stats) get the cached index.html; Blazor's router does the rest.
    const serveIndex = request.mode === 'navigate' && !manifestUrlList.some(url => url === request.url);
    const cache = await caches.open(cacheName);
    const cached = await cache.match(serveIndex ? new URL('index.html', baseUrl).href : request);
    return cached || fetch(request);
}

async function fromFontCache(request) {
    const cache = await caches.open(fontCacheName);
    const cached = await cache.match(request);
    if (cached) return cached;
    try {
        const response = await fetch(request);
        if (response.ok || response.type === 'opaque') cache.put(request, response.clone());
        return response;
    } catch (e) {
        return Response.error();
    }
}

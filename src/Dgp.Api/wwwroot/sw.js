// Caches the application shell so the app opens without a connection (ticket drafts are kept in
// localStorage by the page). API calls always go to the network and are never cached.
// هذا الـ Service Worker: يخلي الموقع يتثبت كتطبيق على الجوال، ويحفظ واجهة التطبيق عشان تفتح بسرعة
// بيانات الـ API ما تنحفظ هنا أبداً، دايماً تجي من السيرفر عشان تكون محدثة
const CACHE = 'dgp-shell-v2';
const SHELL = [
  './', 'index.html', 'css/app.css', 'manifest.webmanifest', 'icons/icon.svg', 'icons/fcit-kau-logo.png',
  'lib/bootstrap/bootstrap.min.css', 'lib/bootstrap/bootstrap.bundle.min.js',
  'lib/bootstrap-icons/bootstrap-icons.min.css', 'lib/bootstrap-icons/fonts/bootstrap-icons.woff2',
  'js/app.js', 'js/api.js', 'js/ui.js',
  'js/views/login.js', 'js/views/home.js', 'js/views/tickets.js', 'js/views/chat.js', 'js/views/scan.js',
  'js/views/bookings.js', 'js/views/facilities.js', 'js/views/kb.js', 'js/views/reports.js',
];

self.addEventListener('install', (e) => {
  e.waitUntil(caches.open(CACHE).then((c) => c.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (e) => {
  e.waitUntil(caches.keys().then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
    .then(() => self.clients.claim()));
});

self.addEventListener('fetch', (e) => {
  const url = new URL(e.request.url);
  if (e.request.method !== 'GET' || url.origin !== location.origin || url.pathname.startsWith('/api/')) return;
  // Network first so deployments are picked up immediately; fall back to the cached shell offline.
  e.respondWith(fetch(e.request).then((res) => {
    if (res.ok) { const copy = res.clone(); caches.open(CACHE).then((c) => c.put(e.request, copy)); }
    return res;
  }).catch(() => caches.match(e.request).then((r) => r || caches.match('index.html'))));
});

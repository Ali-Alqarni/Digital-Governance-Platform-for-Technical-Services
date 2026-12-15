import { api, auth } from './api.js';
import { h, icon, mount, label, fmt, toast, spinner, showError } from './ui.js';
import { loginView } from './views/login.js';
import { homeView } from './views/home.js';
import { ticketListView, ticketNewView, ticketDetailView } from './views/tickets.js';
import { chatView } from './views/chat.js';
import { scanView, qrView } from './views/scan.js';
import { bookingListView, bookingNewView, bookingDetailView, calendarView } from './views/bookings.js';
import { facilityListView, facilityDetailView, assetDetailView, labelsView } from './views/facilities.js';
import { kbListView, kbEditView } from './views/kb.js';
import { reportsView, auditView } from './views/reports.js';

const app = document.getElementById('app');

// [pattern, view, allowed roles (undefined = any signed-in user)]
const routes = [
  ['/', homeView],
  ['/tickets', ticketListView],
  ['/tickets/new', ticketNewView, ['Student', 'AcademicStaff']],
  ['/tickets/:id', ticketDetailView],
  ['/chat', chatView, ['Student', 'AcademicStaff']],
  ['/chat/:id', chatView, ['Student', 'AcademicStaff']],
  ['/scan', scanView],
  ['/qr/:code', qrView],
  ['/bookings', bookingListView, ['AcademicStaff', 'TechnicalStaff']],
  ['/bookings/new', bookingNewView, ['AcademicStaff']],
  ['/bookings/:id/edit', bookingNewView, ['AcademicStaff']],
  ['/bookings/:id', bookingDetailView, ['AcademicStaff', 'TechnicalStaff']],
  ['/calendar', calendarView],
  ['/facilities', facilityListView],
  ['/facilities/:id', facilityDetailView],
  ['/assets/:id', assetDetailView],
  ['/labels', labelsView, ['TechnicalStaff']],
  ['/kb', kbListView],
  ['/kb/new', kbEditView, ['TechnicalStaff']],
  ['/kb/:id/edit', kbEditView, ['TechnicalStaff']],
  ['/reports', reportsView, ['TechnicalStaff']],
  ['/audit', auditView, ['TechnicalStaff']],
];

// هذا الراوتر: يشوف الرابط بعد # ويقرر أي صفحة يعرض، ويتأكد إن دور المستخدم مسموح له يشوفها
function match(path) {
  for (const [pattern, view, roles] of routes) {
    const p = pattern.split('/'), a = path.split('/');
    if (p.length !== a.length) continue;
    const params = {};
    if (p.every((seg, i) => (seg.startsWith(':') ? ((params[seg.slice(1)] = decodeURIComponent(a[i])), true) : seg === a[i])))
      return { view, roles, params };
  }
  return null;
}

function navItems() {
  const r = auth.role;
  const items = [['#/', 'house', 'Home']];
  if (r === 'TechnicalStaff') {
    items.push(['#/tickets', 'list-task', 'Queue'], ['#/bookings', 'calendar-check', 'Bookings'], ['#/scan', 'qr-code-scan', 'Scan'],
      ['#/facilities', 'building', 'Facilities'], ['#/kb', 'journal-text', 'Knowledge'], ['#/reports', 'bar-chart', 'Reports']);
  } else {
    items.push(['#/chat', 'robot', 'Assistant'], ['#/scan', 'qr-code-scan', 'Scan'], ['#/tickets', 'ticket-detailed', 'Tickets']);
    if (r === 'AcademicStaff') items.push(['#/bookings', 'calendar-check', 'Bookings']);
    items.push(['#/calendar', 'calendar3', 'Calendar']);
  }
  return items;
}

function renderShell() {
  const signedIn = !!auth.token;
  document.getElementById('topbar').classList.toggle('d-none', !signedIn);
  document.getElementById('tabbar').classList.toggle('d-none', !signedIn);
  if (!signedIn) return;

  document.getElementById('meName').textContent = auth.user.fullName;
  document.getElementById('meRole').textContent = label(auth.role);

  const current = '#' + (location.hash.slice(1).split('?')[0] || '/');
  const isActive = (href) => (href === '#/' ? current === '#/' : current.startsWith(href));
  mount(document.getElementById('navLinks'), navItems().map(([href, ic, text]) =>
    h('li', { class: 'nav-item' }, h('a', { class: `nav-link ${isActive(href) ? 'active' : ''}`, href }, icon(ic, 'me-1'), text))));

  // Mobile tab bar: five slots, the scan button in the middle.
  const all = navItems();
  const scan = all.find((i) => i[0] === '#/scan');
  const others = all.filter((i) => i !== scan).slice(0, 4);
  const tabs = [...others.slice(0, 2), scan, ...others.slice(2, 4)].filter(Boolean);
  mount(document.getElementById('tabbar'), tabs.map(([href, ic, text]) =>
    h('a', { href, class: `${isActive(href) ? 'active' : ''} ${href === '#/scan' ? 'scan' : ''}` }, icon(ic), h('span', {}, text))));
}

let currentCleanup = null;

async function router() {
  const raw = location.hash.slice(1) || '/';
  const [path, queryString] = raw.split('?');
  const query = Object.fromEntries(new URLSearchParams(queryString || ''));

  if (typeof currentCleanup === 'function') { try { currentCleanup(); } catch { /* ignore */ } }
  currentCleanup = null;

  if (!auth.token) {
    renderShell();
    if (path.startsWith('/qr/')) sessionStorage.setItem('dgp.afterLogin', location.hash);
    currentCleanup = loginView(app, onLoggedIn);
    return;
  }
  if (path === '/login') { location.hash = '#/'; return; }

  renderShell();
  const m = match(path);
  if (!m) return mount(app, h('div', { class: 'alert alert-warning' }, 'Page not found. ', h('a', { href: '#/' }, 'Go home')));
  if (m.roles && !m.roles.includes(auth.role))
    return mount(app, h('div', { class: 'alert alert-warning' }, 'This page is not available for your role.'));

  mount(app, spinner());
  window.scrollTo(0, 0);
  try {
    currentCleanup = await m.view(app, m.params, query);
  } catch (err) {
    if (err?.status === 401) return;
    mount(app, h('div', { class: 'alert alert-danger' }, err.message || 'Something went wrong.'));
  }
}

function onLoggedIn() {
  const next = sessionStorage.getItem('dgp.afterLogin');
  sessionStorage.removeItem('dgp.afterLogin');
  location.hash = next || '#/';
  router();
  pollNotifications();
}

// ---------- Notifications (FR23) ----------
let pollTimer = null;
async function pollNotifications() {
  clearTimeout(pollTimer);
  if (!auth.token) return;
  try {
    const data = await api.get('/api/notifications');
    const count = document.getElementById('notifCount');
    count.textContent = data.unread > 9 ? '9+' : data.unread;
    count.classList.toggle('d-none', data.unread === 0);
    const menu = document.getElementById('notifMenu');
    mount(menu,
      h('div', { class: 'd-flex justify-content-between align-items-center px-3 py-2 border-bottom' },
        h('strong', {}, 'Notifications'),
        data.unread ? h('button', { class: 'btn btn-sm btn-link p-0', onclick: async (e) => { e.stopPropagation(); await api.post('/api/notifications/read-all'); pollNotifications(); } }, 'Mark all read') : null),
      data.items.length === 0 ? h('div', { class: 'p-3 text-muted small' }, 'No notifications yet.') :
        data.items.map((n) => h('a', {
          class: `notif-item ${n.isRead ? '' : 'unread'}`, href: n.link || '#/',
          onclick: () => { if (!n.isRead) api.post(`/api/notifications/${n.id}/read`).then(pollNotifications).catch(() => {}); },
        }, h('div', { class: 'fw-semibold' }, n.title), h('div', {}, n.message), h('div', { class: 'muted-sm' }, fmt.ago(n.createdAt)))));
  } catch { /* polling is best effort */ }
  pollTimer = setTimeout(pollNotifications, 30000);
}

document.getElementById('logoutBtn').addEventListener('click', () => {
  auth.clear();
  clearTimeout(pollTimer);
  location.hash = '#/login';
});

// ---------- Offline support ----------
function updateOnline() {
  document.getElementById('offlineBanner').classList.toggle('d-none', navigator.onLine);
  if (navigator.onLine && localStorage.getItem('dgp.offlineDraft') && auth.isRequester)
    toast('You are back online. You have a saved ticket draft — open "New ticket" to submit it.', 'info');
}
window.addEventListener('online', updateOnline);
window.addEventListener('offline', updateOnline);

if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').catch(() => {});

window.addEventListener('hashchange', router);
window.addEventListener('unhandledrejection', (e) => { if (e.reason?.status !== 401) showError(e.reason); });
updateOnline();
router();
pollNotifications();

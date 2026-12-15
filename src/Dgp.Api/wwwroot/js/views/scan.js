import { api, auth } from '../api.js';
import { h, icon, mount, card, badge, fmt, empty, onSubmit } from '../ui.js';

let libPromise = null;
function loadScanner() {
  libPromise ??= new Promise((resolve, reject) => {
    const s = document.createElement('script');
    s.src = 'lib/html5-qrcode/html5-qrcode.min.js';
    s.onload = () => resolve(window.__Html5QrcodeLibrary__);
    s.onerror = () => reject(new Error('Could not load the QR scanner.'));
    document.head.append(s);
  });
  return libPromise;
}

export const extractCode = (text) => {
  const m = /\/qr\/([^/?#\s]+)/i.exec(text);
  return (m ? m[1] : text).trim().toLowerCase();
};

/** Camera QR scanning (FR29). Works on phones and laptops; camera access needs HTTPS or localhost. */
export async function scanView(root) {
  const reader = h('div', { id: 'qr-reader' });
  const status = h('div', { class: 'text-center small text-muted mt-2' }, 'Starting camera…');
  const manual = onSubmit(h('form', { class: 'input-group' },
    h('input', { class: 'form-control', name: 'code', placeholder: 'Or type the code under the label, e.g. a-prj-101', required: true, 'aria-label': 'QR code' }),
    h('button', { class: 'btn btn-outline-brand', type: 'submit' }, 'Open')),
  async (fd) => { location.hash = `#/qr/${encodeURIComponent(extractCode(fd.get('code')))}`; });

  mount(root,
    h('h1', { class: 'page-title mb-1' }, icon('qr-code-scan', 'me-2 text-brand'), 'Scan a QR label'),
    h('p', { class: 'text-muted' }, 'Point your camera at the label on a device or room door. The record opens immediately, and new tickets are filled with the right asset and location.'),
    card(null, [reader, status]),
    card('No camera?', manual));

  let scanner = null;
  let done = false;
  try {
    const lib = await loadScanner();
    scanner = new lib.Html5Qrcode('qr-reader', { verbose: false });
    // هنا نشغل الكاميرا الخلفية في الجوال ونبدأ نقرأ الـ QR
    await scanner.start({ facingMode: 'environment' }, { fps: 10, qrbox: { width: 240, height: 240 } }, (text) => {
      if (done) return;
      done = true;
      if (navigator.vibrate) navigator.vibrate(80);
      // أول ما يقرأ الكود: نطفي الكاميرا ونروح لصفحة الجهاز اللي يخصه هذا الكود
      scanner.stop().catch(() => {}).finally(() => { location.hash = `#/qr/${encodeURIComponent(extractCode(text))}`; });
    }, () => {});
    status.textContent = 'Hold the label inside the square.';
  } catch (err) {
    status.className = 'alert alert-warning small mt-2 mb-0';
    status.textContent = `Camera unavailable (${err?.message || err}). Use the code field below instead.`;
  }

  return () => { if (scanner?.isScanning) scanner.stop().catch(() => {}); };
}

/** What opens after a scan (report 4.4.3): status, history and the next actions. */
export async function qrView(root, params) {
  const data = await api.get(`/api/qr/${encodeURIComponent(params.code)}`);
  const code = data.code;
  const actions = auth.isRequester ? h('div', { class: 'd-flex flex-wrap gap-2 mb-3' },
    h('a', { class: 'btn btn-brand', href: `#/chat?qr=${code}` }, icon('robot', 'me-1'), 'Get quick help'),
    h('a', { class: 'btn btn-outline-danger', href: `#/tickets/new?qr=${code}` }, icon('exclamation-triangle', 'me-1'), 'Report a problem')) : null;

  if (data.asset) {
    const { asset: a, maintenance, tickets } = data.asset;
    mount(root,
      h('div', { class: 'd-flex flex-wrap align-items-center gap-2 mb-1' }, h('h1', { class: 'page-title' }, a.name), badge('ready', a.readiness)),
      h('div', { class: 'text-muted small mb-3' }, `${a.tag} · ${a.facility.code} ${a.facility.name}${a.serialNumber ? ` · S/N ${a.serialNumber}` : ''}`),
      actions,
      auth.isTech ? h('a', { class: 'btn btn-sm btn-outline-brand mb-3', href: `#/assets/${a.id}` }, 'Open full asset record') : null,
      h('div', { class: 'row g-3' },
        h('div', { class: 'col-md-6' }, card('Tickets for this device', tickets.length ? tickets.slice(0, 8).map((t) => h('a', { class: 'list-row', href: `#/tickets/${t.id}` },
          h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'text-truncate' }, t.title), badge('status', t.status)),
          h('div', { class: 'muted-sm' }, `${t.number} · ${fmt.dt(t.createdAt)}`))) : empty('No tickets reported.', 'check2-circle'), { flush: true })),
        h('div', { class: 'col-md-6' }, card('Maintenance history', maintenance.length ? h('ul', { class: 'timeline' }, maintenance.slice(0, 8).map((m) =>
          h('li', {}, h('div', { class: 'small' }, m.description), h('div', { class: 'muted-sm' }, `${m.performedBy.fullName} · ${fmt.dt(m.performedAt)}`)))) : empty('No maintenance recorded.', 'tools')))));
  } else {
    const { facility: f, assets, upcomingBookings } = data.facility;
    mount(root,
      h('div', { class: 'd-flex flex-wrap align-items-center gap-2 mb-1' }, h('h1', { class: 'page-title' }, f.name), badge('ready', f.readiness)),
      h('div', { class: 'text-muted small mb-3' }, `${f.code} · ${f.building}, room ${f.room}`),
      f.readinessNote ? h('div', { class: 'alert alert-warning small' }, f.readinessNote) : null,
      actions,
      auth.isTech ? h('a', { class: 'btn btn-sm btn-outline-brand mb-3', href: `#/facilities/${f.id}` }, 'Open facility record') : null,
      h('div', { class: 'row g-3' },
        h('div', { class: 'col-md-6' }, card('Equipment in this room', assets.length ? assets.map((a) => h(auth.isTech ? 'a' : 'div', { class: 'list-row', href: auth.isTech ? `#/assets/${a.id}` : undefined },
          h('div', { class: 'd-flex justify-content-between' }, h('span', {}, `${a.tag} · ${a.name}`), badge('ready', a.readiness)))) : empty('No assets registered.'), { flush: true })),
        h('div', { class: 'col-md-6' }, card('Upcoming bookings', upcomingBookings.length ? upcomingBookings.map((b) => h('div', { class: 'list-row' },
          h('div', { class: 'd-flex justify-content-between' }, h('span', {}, `${fmt.d(b.startAt)} ${fmt.t(b.startAt)}–${fmt.t(b.endAt)}`), badge('status', b.status)))) : empty('No upcoming bookings.', 'calendar'), { flush: true }))));
  }
}

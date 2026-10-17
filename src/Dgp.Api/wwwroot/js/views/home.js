import { api, auth } from '../api.js';
import { h, icon, mount, badge, fmt, card, empty, label } from '../ui.js';

export function ticketRow(t) {
  return h('a', { class: 'list-row', href: `#/tickets/${t.id}` },
    h('div', { class: 'd-flex justify-content-between gap-2' },
      h('div', { class: 'fw-semibold text-truncate' }, t.title),
      badge('status', t.status)),
    h('div', { class: 'd-flex flex-wrap gap-2 align-items-center muted-sm mt-1' },
      h('span', {}, t.number), badge('prio', t.priority),
      t.facility ? h('span', {}, icon('geo-alt'), ' ', t.facility.code) : null,
      t.asset ? h('span', {}, icon('upc'), ' ', t.asset.tag) : null,
      t.status !== 'Closed' ? badge('sla', t.sla) : null,
      h('span', { class: 'ms-auto' }, fmt.ago(t.updatedAt))));
}

export function bookingRow(b) {
  return h('a', { class: 'list-row', href: `#/bookings/${b.id}` },
    h('div', { class: 'd-flex justify-content-between gap-2' },
      h('div', { class: 'fw-semibold text-truncate' }, `${b.facility.code} · ${b.purpose}`), badge('status', b.status)),
    h('div', { class: 'muted-sm mt-1' }, `${fmt.d(b.startAt)} ${fmt.t(b.startAt)}–${fmt.t(b.endAt)} · ${b.number}`,
      auth.isTech ? ` · ${b.requester.fullName}` : ''));
}

const qa = (href, ic, text, primary = false) =>
  h('div', { class: 'col-6 col-md-3' }, h('a', { class: `quick-action ${primary ? 'primary' : ''}`, href }, icon(ic), h('span', {}, text)));

const stat = (value, text, href, cls = '') =>
  h('div', { class: 'col-6 col-lg-3' }, h(href ? 'a' : 'div', { class: 'stat d-block text-decoration-none text-body', href },
    h('div', { class: `v ${cls}` }, value), h('div', { class: 'l' }, text)));

export async function homeView(root) {
  const first = auth.user.fullName.replace(/^Dr\.\s*/, '').split(' ')[0];
  const greeting = h('div', { class: 'mb-3' },
    h('h1', { class: 'page-title' }, `Welcome, ${auth.isAcademic ? 'Dr. ' : ''}${first}`),
    h('div', { class: 'text-muted small' }, label(auth.role)));

  if (auth.isTech) return techHome(root, greeting);

  const [tickets, bookings] = await Promise.all([
    api.get('/api/tickets', { pageSize: 5 }),
    auth.isAcademic ? api.get('/api/bookings', { from: new Date().toISOString() }) : Promise.resolve([]),
  ]);

  mount(root, greeting,
    h('div', { class: 'row g-2 mb-3' },
      qa('#/chat', 'robot', 'Ask the assistant', true),
      qa('#/scan', 'qr-code-scan', 'Scan a QR label'),
      qa('#/tickets/new', 'plus-circle', 'New ticket'),
      auth.isAcademic ? qa('#/bookings/new', 'calendar-plus', 'Book a lab') : qa('#/calendar', 'calendar3', 'Lab calendar')),
    h('div', { class: 'alert alert-light border small' }, icon('lightbulb', 'me-1 text-warning'),
      'Tip: most common problems (Wi-Fi, projector input, login) are solved in a minute by the assistant. If it can\'t help, it fills the ticket for you.'),
    h('div', { class: 'row g-3' },
      h('div', { class: auth.isAcademic ? 'col-lg-7' : 'col-12' },
        card('My recent tickets', tickets.items.length ? tickets.items.map(ticketRow) : empty('No tickets yet.'),
          { flush: true, actions: h('a', { href: '#/tickets', class: 'small' }, 'View all') })),
      auth.isAcademic ? h('div', { class: 'col-lg-5' },
        card('My upcoming bookings', bookings.length ? bookings.slice(0, 5).map(bookingRow) : empty('No upcoming bookings.', 'calendar'),
          { flush: true, actions: h('a', { href: '#/bookings', class: 'small' }, 'View all') })) : null));
}

async function techHome(root, greeting) {
  const [mine, queue, pending, facilities] = await Promise.all([
    api.get('/api/tickets', { mine: true, openOnly: true, pageSize: 8 }),
    api.get('/api/tickets', { status: 'New', pageSize: 8 }),
    api.get('/api/bookings', { status: 'Requested' }),
    api.get('/api/facilities'),
  ]);
  const notReady = facilities.filter((f) => f.readiness !== 'Ready');
  const breached = [...mine.items, ...queue.items].filter((t) => t.sla === 'Breached').length;

  mount(root, greeting,
    h('div', { class: 'row g-2 mb-3' },
      stat(queue.total, 'Unassigned tickets', '#/tickets?status=New'),
      stat(mine.total, 'Assigned to me (open)', '#/tickets?mine=true&openOnly=true'),
      stat(pending.length, 'Bookings awaiting decision', '#/bookings?status=Requested'),
      stat(breached, 'SLA breached (shown)', null, breached ? 'text-danger' : '')),
    h('div', { class: 'row g-3' },
      h('div', { class: 'col-lg-6' },
        card('New tickets', queue.items.length ? queue.items.map(ticketRow) : empty('Queue is clear.', 'check2-circle'),
          { flush: true, actions: h('a', { href: '#/tickets', class: 'small' }, 'Full queue') }),
        card('Assigned to me', mine.items.length ? mine.items.map(ticketRow) : empty('Nothing assigned.'), { flush: true })),
      h('div', { class: 'col-lg-6' },
        card('Booking requests', pending.length ? pending.slice(0, 6).map(bookingRow) : empty('No pending requests.', 'calendar-check'),
          { flush: true, actions: h('a', { href: '#/calendar', class: 'small' }, 'Calendar') }),
        card('Facility readiness', notReady.length
          ? notReady.map((f) => h('a', { class: 'list-row', href: `#/facilities/${f.id}` },
              h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'fw-semibold' }, `${f.code} · ${f.name}`), badge('ready', f.readiness)),
              f.readinessNote ? h('div', { class: 'muted-sm' }, f.readinessNote) : null))
          : empty('All facilities are ready.', 'check2-circle'), { flush: true }))));
}

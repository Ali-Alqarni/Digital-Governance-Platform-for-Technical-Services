import { api } from '../api.js';
import { h, icon, mount, card, empty, fmt, label, pageHeader, badge } from '../ui.js';

const pad = (n) => String(n).padStart(2, '0');
const iso = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;

const stat = (value, text, hint) => h('div', { class: 'col-6 col-md-4 col-xl-2' },
  h('div', { class: 'stat', title: hint }, h('div', { class: 'v' }, value), h('div', { class: 'l' }, text)));

function bars(items) {
  if (!items.length) return empty('No data.', 'bar-chart');
  const max = Math.max(...items.map((i) => i.count), 1);
  return h('div', {}, items.map((i) => h('div', { class: 'mb-2' },
    h('div', { class: 'd-flex justify-content-between small' }, h('span', {}, label(i.label)), h('strong', {}, i.count)),
    h('div', { class: 'bar' }, h('span', { style: `width:${(100 * i.count) / max}%` })))));
}

/** Operational dashboard generated from system records (FR22). */
export async function reportsView(root, _params, query) {
  const to = query.to ? new Date(`${query.to}T23:59:59`) : new Date();
  const from = query.from ? new Date(`${query.from}T00:00`) : new Date(to.getTime() - 30 * 86400000);
  const d = await api.get('/api/reports/dashboard', { from: from.toISOString(), to: to.toISOString() });

  const range = h('form', { class: 'd-flex gap-2 align-items-center no-print' },
    h('input', { class: 'form-control form-control-sm', type: 'date', name: 'from', value: iso(from), 'aria-label': 'From' }),
    h('span', { class: 'small' }, '–'),
    h('input', { class: 'form-control form-control-sm', type: 'date', name: 'to', value: iso(to), 'aria-label': 'To' }),
    h('button', { class: 'btn btn-sm btn-outline-brand', type: 'submit' }, 'Apply'),
    h('button', { class: 'btn btn-sm btn-light', type: 'button', onclick: () => window.print() }, icon('printer')));
  range.addEventListener('submit', (e) => { e.preventDefault(); const fd = new FormData(range); location.hash = `#/reports?from=${fd.get('from')}&to=${fd.get('to')}`; });

  const weekMax = Math.max(1, ...d.weekly.map((w) => Math.max(w.created, w.resolved)));
  const weekly = h('div', { class: 'd-flex align-items-end gap-2', style: 'height:160px' }, d.weekly.map((w) => h('div', { class: 'flex-fill text-center', title: `Created ${w.created}, resolved ${w.resolved}` },
    h('div', { class: 'd-flex align-items-end justify-content-center gap-1', style: 'height:130px' },
      h('div', { style: `width:14px;background:#0b5d4b;height:${(120 * w.created) / weekMax}px;border-radius:3px 3px 0 0` }),
      h('div', { style: `width:14px;background:#7fc4b3;height:${(120 * w.resolved) / weekMax}px;border-radius:3px 3px 0 0` })),
    h('div', { class: 'muted-sm' }, fmt.dm(w.weekStart)))));

  mount(root,
    pageHeader('Operations dashboard', range, h('a', { class: 'btn btn-sm btn-light no-print', href: '#/audit' }, icon('journal-check'), ' Audit log')),
    h('div', { class: 'text-muted small mb-3' }, `${fmt.d(d.from)} – ${fmt.d(d.to)} · generated from live records`),
    h('div', { class: 'row g-2 mb-3' },
      stat(d.ticketsCreated, 'Tickets created'),
      stat(d.openTickets, 'Open backlog'),
      stat(fmt.num(d.avgFirstResponseMinutes, ' min'), 'Avg first response', 'Time from submission to first technician action'),
      stat(fmt.num(d.mttrHours, ' h'), 'MTTR', 'Mean time to resolve'),
      stat(fmt.num(d.slaCompliancePercent, '%'), 'SLA compliance', 'Resolved within the resolution target'),
      stat(fmt.num(d.reopenRatePercent, '%'), 'Reopen rate'),
      stat(fmt.num(d.avgRating, ' ★'), `Avg rating (${d.feedbackCount})`),
      stat(fmt.num(d.deflectionRatePercent, '%'), 'Chatbot deflection', 'Chats resolved without a ticket ÷ (resolved + escalated)'),
      stat(`${d.chatResolved}/${d.chatSessions}`, 'Chats resolved'),
      stat(fmt.num(d.bookingUtilizationPercent, '%'), 'Booking utilisation', 'Approved hours ÷ teaching hours (Sun–Thu, 10 h/day)'),
      stat(d.conflictAttempts, 'Conflicting requests blocked'),
      stat(d.facilitiesNotReady, 'Facilities Not Ready')),
    h('div', { class: 'row g-3' },
      h('div', { class: 'col-lg-8' }, card(h('span', {}, 'Weekly volume ', h('span', { class: 'muted-sm' }, '■ created  ', h('span', { style: 'color:#7fc4b3' }, '■'), ' resolved')), weekly)),
      h('div', { class: 'col-lg-4' }, card('Backlog ageing', bars(d.backlogAging))),
      h('div', { class: 'col-md-6 col-lg-4' }, card('By category', bars(d.byCategory))),
      h('div', { class: 'col-md-6 col-lg-4' }, card('By priority', bars(d.byPriority))),
      h('div', { class: 'col-md-6 col-lg-4' }, card('By status', bars(d.byStatus))),
      h('div', { class: 'col-lg-6' }, card('Technician workload', h('div', { class: 'table-responsive' }, h('table', { class: 'table table-sm mb-0' },
        h('thead', {}, h('tr', {}, ['Technician', 'Open', 'Resolved', 'Avg resolve', 'Rating'].map((c) => h('th', {}, c)))),
        h('tbody', {}, d.workload.map((w) => h('tr', {}, h('td', {}, w.fullName), h('td', {}, w.open), h('td', {}, w.resolvedInPeriod),
          h('td', {}, fmt.num(w.avgResolutionHours, ' h')), h('td', {}, fmt.num(w.avgRating, ' ★'))))))))),
      h('div', { class: 'col-lg-6' }, card('Most affected facilities', d.topFacilities.length ? d.topFacilities.map((f) => h('a', { class: 'list-row', href: `#/facilities/${f.id}` },
        h('div', { class: 'd-flex justify-content-between' }, h('span', {}, `${f.code} · ${f.name}`), h('span', {}, badge('ready', f.readiness), ` ${f.tickets}`)))) : empty('No data.'), { flush: true }),
        card('Recurring assets (2+ tickets)', d.recurringAssets.length ? d.recurringAssets.map((a) => h('a', { class: 'list-row', href: `#/assets/${a.id}` },
          h('div', { class: 'd-flex justify-content-between' }, h('span', {}, `${a.tag} · ${a.name} (${a.facility})`), h('strong', {}, a.tickets)))) : empty('No recurring faults. 🎉', 'check2-circle'), { flush: true })),
      h('div', { class: 'col-12' }, card('Bookings', h('div', { class: 'small' },
        `Requested ${d.bookingsRequested} · approved ${d.bookingsApproved} · rejected ${d.bookingsRejected} · conflicting attempts blocked ${d.conflictAttempts} · QR scans ${d.qrScans}`)))));
}

export async function auditView(root, _params, query) {
  const rows = await api.get('/api/audit', { entityType: query.entityType, entityId: query.entityId, take: 200 });
  mount(root, pageHeader('Audit log'),
    card(null, h('div', { class: 'table-responsive' }, h('table', { class: 'table table-sm small' },
      h('thead', {}, h('tr', {}, ['When', 'Who', 'Action', 'Entity', 'Details'].map((c) => h('th', {}, c)))),
      h('tbody', {}, rows.map((r) => h('tr', {}, h('td', { class: 'text-nowrap' }, fmt.dt(r.createdAt)), h('td', {}, r.actorName || '—'),
        h('td', {}, h('code', {}, r.action)), h('td', {}, `${r.entityType} ${r.entityId ?? ''}`), h('td', { class: 'text-break' }, r.details || ''))))))));
}

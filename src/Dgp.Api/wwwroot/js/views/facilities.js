import { api, auth } from '../api.js';
import { h, icon, mount, badge, fmt, card, empty, field, select, onSubmit, dialog, toast, pageHeader, label, READINESS, CATEGORIES } from '../ui.js';

async function qrImage(url, alt) {
  const img = h('img', { alt, class: 'img-fluid' });
  api.blob(url).then((b) => { img.src = URL.createObjectURL(b); }).catch(() => { img.alt = 'QR unavailable'; });
  return img;
}

export async function facilityListView(root) {
  const list = await api.get('/api/facilities');
  mount(root,
    pageHeader('Facilities & readiness',
      auth.isTech ? h('a', { class: 'btn btn-outline-brand', href: '#/labels' }, icon('printer'), ' Print QR labels') : null,
      auth.isTech ? h('button', { class: 'btn btn-brand', onclick: createFacility }, icon('plus-lg'), ' Add facility') : null),
    h('div', { class: 'row g-3' }, list.map((f) => h('div', { class: 'col-md-6 col-xl-4' },
      h('a', { class: 'card h-100 text-decoration-none text-body', href: `#/facilities/${f.id}` }, h('div', { class: 'card-body' },
        h('div', { class: 'd-flex justify-content-between align-items-start' }, h('div', {}, h('div', { class: 'fw-semibold' }, f.name), h('div', { class: 'muted-sm' }, `${f.code} · ${f.building} ${f.room}`)), badge('ready', f.readiness)),
        f.readinessNote ? h('div', { class: 'small text-warning-emphasis mt-2' }, f.readinessNote) : null,
        h('div', { class: 'd-flex gap-3 muted-sm mt-2' },
          h('span', {}, icon('tag', 'me-1'), label(f.type)), h('span', {}, icon('people', 'me-1'), f.capacity),
          h('span', {}, icon('cpu', 'me-1'), `${f.assetCount} assets`), h('span', { class: f.openTickets ? 'text-danger' : '' }, icon('ticket', 'me-1'), `${f.openTickets} open`))))))));

  async function createFacility() {
    const fd = await dialog('Add facility', facilityFields({}), 'Create');
    if (!fd) return;
    try { const f = await api.post('/api/facilities', facilityBody(fd)); toast('Facility created.'); location.hash = `#/facilities/${f.id}`; } catch (err) { toast(err.message, 'danger'); }
  }
}

const facilityFields = (f) => [
  h('div', { class: 'row' }, h('div', { class: 'col-5' }, field('Code *', h('input', { class: 'form-control', name: 'code', required: true, value: f.code }))),
    h('div', { class: 'col-7' }, field('Name *', h('input', { class: 'form-control', name: 'name', required: true, value: f.name })))),
  h('div', { class: 'row' }, h('div', { class: 'col-7' }, field('Building *', h('input', { class: 'form-control', name: 'building', required: true, value: f.building || 'FCIT Building' }))),
    h('div', { class: 'col-5' }, field('Room *', h('input', { class: 'form-control', name: 'room', required: true, value: f.room })))),
  h('div', { class: 'row' }, h('div', { class: 'col-7' }, field('Type', select('type', ['ComputerLab', 'Classroom', 'LectureHall', 'MeetingRoom', 'Other'], f.type))),
    h('div', { class: 'col-5' }, field('Capacity', h('input', { class: 'form-control', type: 'number', name: 'capacity', min: 0, value: f.capacity ?? 30 })))),
  h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', name: 'isBookable', id: 'bk', checked: f.isBookable ?? true }), h('label', { class: 'form-check-label', for: 'bk' }, 'Can be booked')),
];
const facilityBody = (fd) => ({ code: fd.get('code'), name: fd.get('name'), building: fd.get('building'), room: fd.get('room'), type: fd.get('type'), capacity: Number(fd.get('capacity') || 0), isBookable: fd.get('isBookable') === 'on' });

export async function facilityDetailView(root, params) {
  const d = await api.get(`/api/facilities/${params.id}`);
  const f = d.facility;
  const qr = auth.isTech && d.qrCode ? await qrImage(`/api/facilities/${f.id}/qr.png`, `QR label for ${f.code}`) : null;

  mount(root,
    h('div', { class: 'mb-2' }, h('a', { href: '#/facilities', class: 'small' }, icon('arrow-left'), ' Facilities')),
    h('div', { class: 'd-flex flex-wrap gap-2 align-items-center mb-1' }, h('h1', { class: 'page-title me-2' }, f.name), badge('ready', f.readiness)),
    h('div', { class: 'text-muted small mb-3' }, `${f.code} · ${f.building}, room ${f.room} · ${label(f.type)} · ${f.capacity} seats · readiness updated ${fmt.dt(f.readinessUpdatedAt)}`),
    f.readinessNote ? h('div', { class: 'alert alert-warning small' }, f.readinessNote) : null,
    h('div', { class: 'd-flex flex-wrap gap-2 mb-3' },
      auth.isTech ? h('button', { class: 'btn btn-brand', onclick: updateReadiness }, icon('clipboard-check', 'me-1'), 'Update readiness') : null,
      auth.isTech ? h('button', { class: 'btn btn-outline-brand', onclick: addAsset }, icon('plus-lg', 'me-1'), 'Add asset') : null,
      auth.isTech ? h('button', { class: 'btn btn-outline-secondary', onclick: editFacility }, icon('pencil', 'me-1'), 'Edit') : null,
      auth.isAcademic && f.isBookable ? h('a', { class: 'btn btn-brand', href: `#/bookings/new?facilityId=${f.id}` }, icon('calendar-plus', 'me-1'), 'Book this room') : null,
      auth.isRequester && d.qrCode ? h('a', { class: 'btn btn-outline-danger', href: `#/tickets/new?qr=${d.qrCode}` }, 'Report a problem here') : null),
    h('div', { class: 'row g-3' },
      h('div', { class: 'col-lg-8' },
        card(`Assets (${d.assets.length})`, d.assets.length ? d.assets.map((a) => h('a', { class: 'list-row', href: `#/assets/${a.id}` },
          h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'fw-semibold' }, `${a.tag} · ${a.name}`), badge('ready', a.readiness)),
          h('div', { class: 'muted-sm' }, label(a.category), a.openTickets ? h('span', { class: 'text-danger ms-2' }, `${a.openTickets} open ticket(s)`) : null))) : empty('No assets registered.'), { flush: true }),
        card('Recent tickets', d.recentTickets.length ? d.recentTickets.map((t) => h('a', { class: 'list-row', href: `#/tickets/${t.id}` },
          h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'text-truncate' }, t.title), badge('status', t.status)),
          h('div', { class: 'muted-sm' }, `${t.number} · ${fmt.dt(t.createdAt)}`))) : empty('No tickets for this facility.', 'check2-circle'), { flush: true })),
      h('div', { class: 'col-lg-4' },
        qr ? card('QR label', h('div', { class: 'text-center' }, qr, h('div', { class: 'muted-sm mt-1' }, d.qrCode))) : null,
        card('Upcoming bookings', d.upcomingBookings.length ? d.upcomingBookings.map((b) => h(auth.isTech ? 'a' : 'div', { class: 'list-row', href: auth.isTech ? `#/bookings/${b.id}` : undefined },
          h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'small' }, `${fmt.d(b.startAt)} ${fmt.t(b.startAt)}–${fmt.t(b.endAt)}`), badge('status', b.status)))) : empty('None.', 'calendar'), { flush: true }),
        card('Readiness history', d.readinessHistory.length ? h('ul', { class: 'timeline' }, d.readinessHistory.map((l) => h('li', {},
          h('div', { class: 'small' }, `${label(l.from)} → ${label(l.to)}`, h('span', { class: 'text-muted' }, ` · ${l.changedBy.fullName}`)),
          l.note ? h('div', { class: 'small text-body-secondary' }, l.note) : null, h('div', { class: 'muted-sm' }, fmt.dt(l.changedAt))))) : empty('No changes recorded.', 'clock-history')))));

  async function updateReadiness() {
    const fd = await dialog(`Readiness · ${f.code}`, [
      field('Status', select('status', READINESS, f.readiness)),
      field('Note', h('textarea', { class: 'form-control', name: 'note', rows: 3 }), 'Required unless Ready. Owners of upcoming bookings are notified when a room becomes Not Ready.'),
    ], 'Update');
    if (!fd) return;
    try { await api.post(`/api/facilities/${f.id}/readiness`, { status: fd.get('status'), note: fd.get('note') }); toast('Readiness updated.'); facilityDetailView(root, params); } catch (err) { toast(err.message, 'danger'); }
  }
  async function addAsset() {
    const fd = await dialog('Add asset', [
      h('div', { class: 'row' }, h('div', { class: 'col-5' }, field('Tag *', h('input', { class: 'form-control', name: 'tag', required: true, placeholder: 'PRJ-201' }))),
        h('div', { class: 'col-7' }, field('Category', select('category', CATEGORIES, 'Projector')))),
      field('Name *', h('input', { class: 'form-control', name: 'name', required: true })),
      field('Serial number', h('input', { class: 'form-control', name: 'serialNumber' })),
    ], 'Create');
    if (!fd) return;
    try {
      const a = await api.post('/api/assets', { tag: fd.get('tag'), name: fd.get('name'), category: fd.get('category'), serialNumber: fd.get('serialNumber') || null, facilityId: f.id });
      toast('Asset created with a QR label.'); location.hash = `#/assets/${a.id}`;
    } catch (err) { toast(err.message, 'danger'); }
  }
  async function editFacility() {
    const fd = await dialog('Edit facility', facilityFields(f), 'Save');
    if (!fd) return;
    try { await api.put(`/api/facilities/${f.id}`, facilityBody(fd)); toast('Saved.'); facilityDetailView(root, params); } catch (err) { toast(err.message, 'danger'); }
  }
}

export async function assetDetailView(root, params) {
  const d = await api.get(`/api/assets/${params.id}`);
  const a = d.asset;
  const qr = auth.isTech && d.qrCode ? await qrImage(`/api/assets/${a.id}/qr.png`, `QR label for ${a.tag}`) : null;

  mount(root,
    h('div', { class: 'mb-2' }, h('a', { href: `#/facilities/${a.facility.id}`, class: 'small' }, icon('arrow-left'), ` ${a.facility.name}`)),
    h('div', { class: 'd-flex flex-wrap gap-2 align-items-center mb-1' }, h('h1', { class: 'page-title me-2' }, a.name), badge('ready', a.readiness)),
    h('div', { class: 'text-muted small mb-3' }, `${a.tag} · ${label(a.category)} · ${a.facility.code}${a.serialNumber ? ` · S/N ${a.serialNumber}` : ''}`),
    h('div', { class: 'd-flex flex-wrap gap-2 mb-3' },
      auth.isTech ? h('button', { class: 'btn btn-brand', onclick: setReadiness }, icon('clipboard-check', 'me-1'), 'Set readiness') : null,
      auth.isTech ? h('button', { class: 'btn btn-outline-brand', onclick: addMaintenance }, icon('tools', 'me-1'), 'Log maintenance') : null,
      auth.isRequester && d.qrCode ? h('a', { class: 'btn btn-outline-danger', href: `#/tickets/new?qr=${d.qrCode}` }, 'Report a problem') : null),
    h('div', { class: 'row g-3' },
      h('div', { class: 'col-lg-8' },
        card(`Tickets (${d.tickets.length})`, d.tickets.length ? d.tickets.map((t) => h('a', { class: 'list-row', href: `#/tickets/${t.id}` },
          h('div', { class: 'd-flex justify-content-between' }, h('span', { class: 'text-truncate' }, t.title), badge('status', t.status)),
          h('div', { class: 'muted-sm' }, `${t.number} · ${fmt.dt(t.createdAt)}`))) : empty('No tickets for this asset.', 'check2-circle'), { flush: true }),
        card('Maintenance history', d.maintenance.length ? h('ul', { class: 'timeline' }, d.maintenance.map((m) => h('li', {},
          h('div', { class: 'small' }, m.description), h('div', { class: 'muted-sm' }, `${m.performedBy.fullName} · ${fmt.dt(m.performedAt)}`,
            m.ticketId ? [' · ', h('a', { href: `#/tickets/${m.ticketId}` }, 'ticket')] : null)))) : empty('No maintenance recorded.', 'tools'))),
      h('div', { class: 'col-lg-4' }, qr ? card('QR label', h('div', { class: 'text-center' }, qr, h('div', { class: 'muted-sm mt-1' }, d.qrCode),
        h('button', { class: 'btn btn-sm btn-light mt-2 no-print', onclick: () => window.print() }, icon('printer'), ' Print'))) : null)));

  async function setReadiness() {
    const fd = await dialog(`Readiness · ${a.tag}`, [field('Status', select('status', READINESS, a.readiness)), field('Note', h('textarea', { class: 'form-control', name: 'note', rows: 2 }))], 'Update');
    if (!fd) return;
    try { await api.post(`/api/assets/${a.id}/readiness`, { status: fd.get('status'), note: fd.get('note') }); toast('Updated.'); assetDetailView(root, params); } catch (err) { toast(err.message, 'danger'); }
  }
  async function addMaintenance() {
    const fd = await dialog(`Maintenance · ${a.tag}`, [field('What was done *', h('textarea', { class: 'form-control', name: 'description', rows: 3, required: true, minlength: 5 }))], 'Save');
    if (!fd) return;
    try { await api.post(`/api/assets/${a.id}/maintenance`, { description: fd.get('description') }); toast('Logged.'); assetDetailView(root, params); } catch (err) { toast(err.message, 'danger'); }
  }
}

/** Printable sheet of QR labels for every room and asset. */
export async function labelsView(root) {
  const [facilities, assets] = await Promise.all([api.get('/api/facilities'), api.get('/api/assets')]);
  const tile = (url, title, sub) => {
    const img = h('img', { alt: title });
    api.blob(url).then((b) => { img.src = URL.createObjectURL(b); }).catch(() => {});
    return h('div', { class: 'label' }, img, h('div', { class: 'fw-semibold small' }, title), h('div', { class: 'muted-sm' }, sub),
      h('div', { class: 'muted-sm' }, 'Scan to report a problem · TEU'));
  };
  mount(root,
    pageHeader('QR labels', h('button', { class: 'btn btn-brand no-print', onclick: () => window.print() }, icon('printer'), ' Print')),
    h('h2', { class: 'h6 mt-2' }, 'Rooms'),
    h('div', { class: 'label-sheet mb-4' }, facilities.map((f) => tile(`/api/facilities/${f.id}/qr.png`, f.code, f.name))),
    h('h2', { class: 'h6' }, 'Assets'),
    h('div', { class: 'label-sheet' }, assets.map((a) => tile(`/api/assets/${a.id}/qr.png`, a.tag, `${a.name} · ${a.facility.code}`))));
}

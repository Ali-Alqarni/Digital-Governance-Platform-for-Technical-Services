import { api, auth } from '../api.js';
import { h, icon, mount, badge, fmt, card, empty, field, select, onSubmit, dialog, toast, pageHeader, label, BOOKING_STATUSES } from '../ui.js';
import { bookingRow } from './home.js';

const pad = (n) => String(n).padStart(2, '0');
const localDate = (d) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const localTime = (d) => `${pad(d.getHours())}:${pad(d.getMinutes())}`;

export async function bookingListView(root, _params, query) {
  const filters = { status: query.status, facilityId: query.facilityId, mine: query.mine === 'true', from: query.upcoming === 'false' ? undefined : new Date(Date.now() - 86400000).toISOString() };
  const [list, facilities] = await Promise.all([api.get('/api/bookings', filters), api.get('/api/facilities', { bookableOnly: true })]);

  const form = h('form', { class: 'row g-2 align-items-end mb-3' },
    h('div', { class: 'col-6 col-md-3' }, select('status', [['', 'Any status'], ...BOOKING_STATUSES], filters.status)),
    h('div', { class: 'col-6 col-md-3' }, select('facilityId', [['', 'Any facility'], ...facilities.map((f) => [f.id, f.code])], filters.facilityId)),
    h('div', { class: 'col-12 col-md-auto d-flex gap-3 align-items-center' },
      h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', id: 'past', name: 'upcoming', value: 'false', checked: query.upcoming === 'false' }), h('label', { class: 'form-check-label small', for: 'past' }, 'Include past')),
      h('button', { class: 'btn btn-outline-brand', type: 'submit' }, icon('funnel'), ' Filter')));
  form.addEventListener('submit', (e) => {
    e.preventDefault();
    const p = new URLSearchParams();
    for (const [k, v] of new FormData(form).entries()) if (v) p.set(k, v);
    location.hash = `#/bookings?${p}`;
  });

  mount(root,
    pageHeader(auth.isTech ? 'Booking requests' : 'My bookings',
      h('a', { class: 'btn btn-outline-brand', href: '#/calendar' }, icon('calendar3'), ' Calendar'),
      auth.isAcademic ? h('a', { class: 'btn btn-brand', href: '#/bookings/new' }, icon('calendar-plus'), ' Request booking') : null),
    form,
    card(`${list.length} booking${list.length === 1 ? '' : 's'}`, list.length ? list.map(bookingRow) : empty('No bookings found.', 'calendar'), { flush: true }));
}

/** Booking request form (wireframe 4.14). Also used to modify an existing request (FR21). */
// هذي صفحة فورم الحجز. تفتح لما الدكتور يضغط Request booking
export async function bookingNewView(root, params, query) {
  const facilities = await api.get('/api/facilities', { bookableOnly: true });
  const existing = params.id ? await api.get(`/api/bookings/${params.id}`) : null;

  const start = existing ? new Date(existing.startAt) : (() => { const d = new Date(); d.setDate(d.getDate() + 1); d.setHours(8, 0, 0, 0); return d; })();
  const end = existing ? new Date(existing.endAt) : new Date(start.getTime() + 2 * 3600000);

  const facilitySel = select('facilityId', [['', '— Select facility —'], ...facilities.map((f) => [f.id, `${f.code} · ${f.name} (${f.capacity} seats)${f.readiness !== 'Ready' ? ` — ${label(f.readiness)}` : ''}`])],
    existing?.facility.id ?? query.facilityId, { required: true });
  const dateIn = h('input', { class: 'form-control', type: 'date', name: 'date', required: true, value: localDate(start), min: localDate(new Date()) });
  const fromIn = h('input', { class: 'form-control', type: 'time', name: 'from', required: true, value: localTime(start), step: 900 });
  const toIn = h('input', { class: 'form-control', type: 'time', name: 'to', required: true, value: localTime(end), step: 900 });
  const purposeIn = h('input', { class: 'form-control', name: 'purpose', required: true, minlength: 3, maxlength: 300, value: existing?.purpose, placeholder: 'e.g. CPIS-334 lab session' });
  const attendeesIn = h('input', { class: 'form-control', type: 'number', name: 'attendees', min: 1, max: 1000, value: existing?.attendees });
  const specialIn = h('textarea', { class: 'form-control', name: 'special', rows: 3, maxlength: 1000, placeholder: 'Software, extra equipment, room layout… A preparation ticket is opened automatically when approved.' });
  specialIn.value = existing?.specialRequirements || '';

  const availability = h('div', { class: 'small' });
  const readiness = h('div');
  // أول ما يختار المعمل والتاريخ، نجيب الحجوزات الموجودة ذاك اليوم ونعرضها، عشان يشوف الأوقات المحجوزة قبل لا يرسل
  async function refreshAvailability() {
    const fid = facilitySel.value;
    const f = facilities.find((x) => String(x.id) === fid);
    mount(readiness, f && f.readiness !== 'Ready' ? h('div', { class: 'alert alert-warning small py-2' }, icon('exclamation-triangle', 'me-1'),
      `${f.name} is currently ${label(f.readiness)}${f.readinessNote ? `: ${f.readinessNote}` : ''}`) : null);
    if (!fid || !dateIn.value) return mount(availability, h('span', { class: 'text-muted' }, 'Choose a facility and date to see existing bookings.'));
    const dayStart = new Date(`${dateIn.value}T00:00`);
    const dayEnd = new Date(dayStart.getTime() + 86400000);
    const entries = (await api.get('/api/bookings/calendar', { from: dayStart.toISOString(), to: dayEnd.toISOString(), facilityId: fid }))
      .filter((e) => e.id !== existing?.id);
    mount(availability, entries.length
      ? [h('div', { class: 'fw-semibold mb-1' }, 'Already booked that day:'), entries.map((e) => h('div', {}, badge('status', e.status), ` ${fmt.t(e.startAt)}–${fmt.t(e.endAt)}`, e.purpose ? ` · ${e.purpose}` : ''))]
      : h('span', { class: 'text-success' }, icon('check-circle', 'me-1'), 'No bookings yet on this day.'));
  }
  facilitySel.addEventListener('change', refreshAvailability);
  dateIn.addEventListener('change', refreshAvailability);

  const form = onSubmit(h('form', {},
    field('Facility *', facilitySel), readiness,
    h('div', { class: 'row' },
      h('div', { class: 'col-md-4' }, field('Date *', dateIn)),
      h('div', { class: 'col-6 col-md-4' }, field('From *', fromIn)),
      h('div', { class: 'col-6 col-md-4' }, field('To *', toIn))),
    h('div', { class: 'row' },
      h('div', { class: 'col-md-8' }, field('Purpose *', purposeIn)),
      h('div', { class: 'col-md-4' }, field('Attendees', attendeesIn))),
    field('Special requirements', specialIn),
    h('div', { class: 'd-flex gap-2' },
      h('button', { class: 'btn btn-brand', type: 'submit' }, icon('send', 'me-1'), existing ? 'Save changes' : 'Submit request'),
      h('a', { class: 'btn btn-light', href: existing ? `#/bookings/${existing.id}` : '#/bookings' }, 'Cancel'))),
  async () => {
    // هنا يشتغل أول شي بعد الضغط على Submit request: نجمع التاريخ والوقت ونتأكد إن وقت النهاية بعد البداية
    const startAt = new Date(`${dateIn.value}T${fromIn.value}`);
    const endAt = new Date(`${dateIn.value}T${toIn.value}`);
    if (endAt <= startAt) throw new Error('End time must be after start time.');
    const body = {
      facilityId: Number(facilitySel.value), startAt: startAt.toISOString(), endAt: endAt.toISOString(),
      purpose: purposeIn.value, specialRequirements: specialIn.value || null, attendees: attendeesIn.value ? Number(attendeesIn.value) : null,
    };
    // هنا نرسل الطلب للسيرفر: POST إذا حجز جديد، و PUT إذا تعديل حجز موجود
    const saved = existing ? await api.put(`/api/bookings/${existing.id}`, body) : await api.post('/api/bookings', body);
    toast(existing ? 'Booking updated.' : `Request ${saved.number} submitted.`);
    location.hash = `#/bookings/${saved.id}`;
  });

  mount(root, pageHeader(existing ? `Modify ${existing.number}` : 'Request a lab / facility booking'),
    existing?.status === 'Approved' ? h('div', { class: 'alert alert-info small' }, 'Changing an approved booking sends it back for a new decision.') : null,
    h('div', { class: 'row g-3' },
      h('div', { class: 'col-lg-8' }, card(null, form)),
      h('div', { class: 'col-lg-4' }, card('Availability', availability), card(null, h('a', { href: '#/calendar' }, icon('calendar3', 'me-1'), 'Open the full calendar')))));
  refreshAvailability();
}

export async function bookingDetailView(root, params) {
  let b = await api.get(`/api/bookings/${params.id}`);
  const render = () => {
    const mine = b.requester.id === auth.user.id;
    const upcoming = new Date(b.startAt) > new Date();
    const buttons = [];
    if (auth.isTech && b.status === 'Requested') {
      buttons.push(h('button', { class: 'btn btn-success', onclick: () => decide(true) }, icon('check-lg', 'me-1'), 'Approve'));
      buttons.push(h('button', { class: 'btn btn-outline-danger', onclick: () => decide(false) }, icon('x-lg', 'me-1'), 'Reject'));
    }
    if (mine && upcoming && (b.status === 'Requested' || b.status === 'Approved'))
      buttons.push(h('a', { class: 'btn btn-outline-brand', href: `#/bookings/${b.id}/edit` }, icon('pencil', 'me-1'), 'Modify'));
    if ((mine || auth.isTech) && (b.status === 'Requested' || b.status === 'Approved'))
      buttons.push(h('button', { class: 'btn btn-outline-secondary', onclick: cancel }, 'Cancel booking'));

    const dl = (k, v) => [h('dt', { class: 'col-5 text-muted fw-normal' }, k), h('dd', { class: 'col-7' }, v)];
    mount(root,
      h('div', { class: 'mb-2' }, h('a', { href: '#/bookings', class: 'small' }, icon('arrow-left'), ' Bookings')),
      h('div', { class: 'd-flex flex-wrap gap-2 align-items-center mb-1' }, h('h1', { class: 'page-title me-2' }, `${b.facility.code} · ${b.purpose}`), badge('status', b.status)),
      h('div', { class: 'text-muted small mb-3' }, `${b.number} · requested by ${b.requester.fullName} on ${fmt.dt(b.createdAt)}`),
      b.facilityReadiness !== 'Ready' && b.status !== 'Cancelled' && b.status !== 'Rejected'
        ? h('div', { class: 'alert alert-warning small' }, icon('exclamation-triangle', 'me-1'), `${b.facility.name} is currently ${label(b.facilityReadiness)}.`) : null,
      h('div', { class: 'row g-3' },
        h('div', { class: 'col-lg-7' },
          card('Booking', h('dl', { class: 'row small mb-0' },
            dl('Facility', h('a', { href: `#/facilities/${b.facility.id}` }, b.facility.name)),
            dl('When', `${fmt.d(b.startAt)}, ${fmt.t(b.startAt)}–${fmt.t(b.endAt)}`),
            dl('Attendees', b.attendees ?? '—'),
            dl('Special requirements', b.specialRequirements || '—'),
            dl('Decision', b.decidedBy ? `${label(b.status)} by ${b.decidedBy.fullName}, ${fmt.dt(b.decidedAt)}` : 'Pending'),
            dl('Reason', b.decisionReason || '—'),
            b.preparationTicketId ? dl('Preparation ticket', h('a', { href: `#/tickets/${b.preparationTicketId}` }, 'Open ticket')) : null)),
          buttons.length ? card('Actions', h('div', { class: 'd-flex flex-wrap gap-2' }, buttons)) : null),
        h('div', { class: 'col-lg-5' }, card('History', h('ul', { class: 'timeline' }, (b.history || []).map((x) => h('li', {},
          h('div', { class: 'small' }, h('strong', {}, x.actor.fullName), ` · ${x.action}`, h('span', { class: 'text-muted' }, ` · ${fmt.dt(x.createdAt)}`)),
          x.details ? h('div', { class: 'small text-body-secondary' }, x.details) : null)))))));
  };

  async function decide(approve) {
    const needsOverride = approve && b.facilityReadiness === 'NotReady';
    const fd = await dialog(approve ? 'Approve booking' : 'Reject booking', [
      field('Reason *', h('textarea', { class: 'form-control', name: 'reason', rows: 3, required: true, minlength: 3 }), 'Recorded and shown to the requester.'),
      needsOverride ? h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', name: 'override', id: 'ov', required: true }),
        h('label', { class: 'form-check-label small', for: 'ov' }, 'The facility is Not Ready. Approve anyway (logged as an override).')) : null,
    ], approve ? 'Approve' : 'Reject', approve ? 'success' : 'danger');
    if (!fd) return;
    try {
      b = await api.post(`/api/bookings/${b.id}/decision`, { approve, reason: fd.get('reason'), overrideReadiness: fd.get('override') === 'on' });
      toast(approve ? 'Booking approved.' : 'Booking rejected.');
      render();
    } catch (err) { toast(err.message, 'danger'); }
  }

  async function cancel() {
    const fd = await dialog('Cancel booking', [field('Reason', h('textarea', { class: 'form-control', name: 'reason', rows: 2 }))], 'Cancel booking', 'danger');
    if (!fd) return;
    try { b = await api.post(`/api/bookings/${b.id}/cancel`, { reason: fd.get('reason') || null }); toast('Booking cancelled.'); render(); } catch (err) { toast(err.message, 'danger'); }
  }

  render();
}

/** Week calendar across facilities (FR17, wireframe 4.15). Weeks start on Sunday (KSA academic week). */
export async function calendarView(root, _params, query) {
  const facilities = await api.get('/api/facilities', { bookableOnly: true });
  const base = query.week ? new Date(`${query.week}T00:00`) : new Date();
  const weekStart = new Date(base); weekStart.setHours(0, 0, 0, 0); weekStart.setDate(weekStart.getDate() - weekStart.getDay());
  const weekEnd = new Date(weekStart.getTime() + 7 * 86400000);
  const entries = await api.get('/api/bookings/calendar', { from: weekStart.toISOString(), to: weekEnd.toISOString() });

  const days = Array.from({ length: 7 }, (_, i) => new Date(weekStart.getTime() + i * 86400000));
  const today = localDate(new Date());
  const shift = (n) => `#/calendar?week=${localDate(new Date(weekStart.getTime() + n * 7 * 86400000))}`;

  const grid = h('div', { class: 'cal' },
    h('div', { class: 'hd' }, 'Facility'),
    days.map((d) => h('div', { class: `hd ${localDate(d) === today ? 'today' : ''}` }, fmt.d(d))),
    facilities.map((f) => [
      h('div', { class: 'fac' }, f.code, h('div', { class: 'fw-normal muted-sm' }, f.name), f.readiness !== 'Ready' ? badge('ready', f.readiness) : null),
      days.map((d) => {
        const dayEnd = new Date(d.getTime() + 86400000);
        const evs = entries.filter((e) => e.facilityId === f.id && new Date(e.startAt) < dayEnd && new Date(e.endAt) > d);
        return h('div', { class: localDate(d) === today ? 'today' : '' },
          evs.map((e) => h(e.purpose !== null ? 'a' : 'span', { class: `ev ${e.status} ${e.isMine ? 'mine' : ''}`, href: e.purpose !== null && (auth.isTech || e.isMine) ? `#/bookings/${e.id}` : undefined, title: e.purpose || 'Booked' },
            `${fmt.t(e.startAt)}–${fmt.t(e.endAt)}`, e.purpose ? h('div', { class: 'text-truncate' }, e.purpose) : null)),
          auth.isAcademic && d >= new Date(new Date().toDateString()) ? h('a', { class: 'muted-sm d-block', href: `#/bookings/new?facilityId=${f.id}` }, '+') : null);
      })]));

  mount(root,
    pageHeader('Booking calendar',
      h('a', { class: 'btn btn-light', href: shift(-1) }, icon('chevron-left')),
      h('a', { class: 'btn btn-light', href: '#/calendar' }, 'This week'),
      h('a', { class: 'btn btn-light', href: shift(1) }, icon('chevron-right')),
      auth.isAcademic ? h('a', { class: 'btn btn-brand', href: '#/bookings/new' }, icon('calendar-plus'), ' Request') : null),
    h('div', { class: 'small text-muted mb-2' }, `${fmt.d(days[0])} – ${fmt.d(days[6])} · `,
      h('span', { class: 'badge text-bg-success' }, 'Approved'), ' ', h('span', { class: 'badge', style: 'background:#fd7e14' }, 'Requested'), ' · outlined = yours'),
    h('div', { class: 'table-responsive' }, grid));
}

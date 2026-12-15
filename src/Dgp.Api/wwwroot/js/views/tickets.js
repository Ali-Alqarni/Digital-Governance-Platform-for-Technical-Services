import { api, auth } from '../api.js';
import {
  h, icon, mount, badge, fmt, card, empty, label, field, select, onSubmit, action, dialog, toast, pageHeader,
  CATEGORIES, PRIORITIES, TICKET_STATUSES,
} from '../ui.js';
import { ticketRow } from './home.js';

const DRAFT_KEY = 'dgp.offlineDraft';
const CHAT_DRAFT_KEY = 'dgp.ticketDraft';

// ---------- List ----------

export async function ticketListView(root, _params, query) {
  const facilities = await api.get('/api/facilities');
  const filters = { status: query.status, category: query.category, priority: query.priority, facilityId: query.facilityId,
    mine: query.mine === 'true', openOnly: query.openOnly === 'true', search: query.search, page: Number(query.page || 1), pageSize: 20 };
  const data = await api.get('/api/tickets', filters);

  const apply = (fd) => {
    const p = new URLSearchParams();
    for (const [k, v] of fd.entries()) if (v) p.set(k, v === 'on' ? 'true' : v);
    location.hash = `#/tickets?${p}`;
  };
  const form = h('form', { class: 'row g-2 align-items-end mb-3' },
    h('div', { class: 'col-12 col-md-3' }, h('input', { class: 'form-control', name: 'search', placeholder: 'Search number, title…', value: filters.search })),
    h('div', { class: 'col-6 col-md-2' }, select('status', [['', 'Any status'], ...TICKET_STATUSES], filters.status)),
    h('div', { class: 'col-6 col-md-2' }, select('category', [['', 'Any category'], ...CATEGORIES], filters.category)),
    h('div', { class: 'col-6 col-md-2' }, select('priority', [['', 'Any priority'], ...PRIORITIES], filters.priority)),
    auth.isTech ? h('div', { class: 'col-6 col-md-2' }, select('facilityId', [['', 'Any facility'], ...facilities.map((f) => [f.id, f.code])], filters.facilityId)) : null,
    h('div', { class: 'col-12 col-md-auto d-flex gap-3 align-items-center' },
      auth.isTech ? h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', name: 'mine', id: 'fMine', checked: filters.mine }), h('label', { class: 'form-check-label small', for: 'fMine' }, 'Mine')) : null,
      h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', name: 'openOnly', id: 'fOpen', checked: filters.openOnly }), h('label', { class: 'form-check-label small', for: 'fOpen' }, 'Open only')),
      h('button', { class: 'btn btn-outline-brand', type: 'submit' }, icon('funnel'), ' Filter')));
  form.addEventListener('submit', (e) => { e.preventDefault(); apply(new FormData(form)); });

  const pages = Math.ceil(data.total / data.pageSize);
  const pager = pages > 1 ? h('nav', { class: 'mt-3' }, h('ul', { class: 'pagination justify-content-center' },
    Array.from({ length: pages }, (_, i) => i + 1).map((n) => h('li', { class: `page-item ${n === data.page ? 'active' : ''}` },
      h('a', { class: 'page-link', href: `#/tickets?${new URLSearchParams({ ...query, page: n })}` }, n))))) : null;

  mount(root,
    pageHeader(auth.isTech ? 'Ticket queue' : 'My tickets',
      auth.isRequester ? h('a', { class: 'btn btn-brand', href: '#/tickets/new' }, icon('plus-lg'), ' New ticket') : null),
    form,
    card(`${data.total} ticket${data.total === 1 ? '' : 's'}`, data.items.length ? data.items.map(ticketRow) : empty('No tickets match these filters.'), { flush: true }),
    pager);
}

// ---------- New ticket (wireframe 4.10) ----------

export async function ticketNewView(root, _params, query) {
  const [facilities, rules] = await Promise.all([api.get('/api/facilities'), api.get('/api/tickets/attachment-rules')]);

  // Sources of pre-filled data: chatbot escalation, a QR scan, or an offline draft saved earlier.
  let draft = null;
  let source = null;
  try { draft = JSON.parse(sessionStorage.getItem(CHAT_DRAFT_KEY) || 'null'); } catch { /* ignore */ }
  if (draft && query.from === 'chat') source = 'chat';
  else {
    draft = null;
    try { draft = JSON.parse(localStorage.getItem(DRAFT_KEY) || 'null'); } catch { /* ignore */ }
    if (draft) source = 'offline';
  }

  let qrInfo = null;
  if (query.qr) {
    try {
      qrInfo = await api.get(`/api/qr/${encodeURIComponent(query.qr)}`);
      source = 'qr';
    } catch (err) { toast(err.message, 'warning'); }
  }

  const v = draft || {};
  const files = [];
  let assets = [];

  const facilitySel = select('facilityId', [['', '— Select location —'], ...facilities.map((f) => [f.id, `${f.code} · ${f.name}`])], v.facilityId);
  const assetSel = select('assetId', [['', '— Not specific / unknown —']], '');
  async function loadAssets(selected) {
    const fid = facilitySel.value;
    assets = fid ? await api.get('/api/assets', { facilityId: fid }) : [];
    mount(assetSel, h('option', { value: '' }, '— Not specific / unknown —'),
      assets.map((a) => h('option', { value: a.id, selected: String(a.id) === String(selected ?? '') }, `${a.tag} · ${a.name}`)));
  }
  facilitySel.addEventListener('change', () => loadAssets());

  const qrBox = qrInfo ? h('div', { class: 'alert alert-success d-flex gap-2 align-items-start' }, icon('qr-code', 'fs-4'),
    h('div', {}, h('div', { class: 'fw-semibold' }, 'Identified by QR scan'),
      qrInfo.asset ? `${qrInfo.asset.asset.name} (${qrInfo.asset.asset.tag}) — ${qrInfo.asset.asset.facility.name}` : qrInfo.facility.facility.name)) : null;

  if (qrInfo) {
    const fid = qrInfo.asset ? qrInfo.asset.asset.facility.id : qrInfo.facility.facility.id;
    facilitySel.value = fid;
    await loadAssets(qrInfo.asset?.asset.id);
    facilitySel.disabled = true;
    assetSel.disabled = true;
  } else if (v.facilityId) {
    await loadAssets(v.assetId);
  }

  // Drag-and-drop attachments with previews (FR6, FR31).
  const thumbs = h('div', { class: 'thumbs' });
  const fileInput = h('input', { type: 'file', multiple: true, class: 'd-none', accept: rules.allowed.join(',') });
  function renderThumbs() {
    mount(thumbs, files.map((f, i) => h('div', { class: 'thumb' },
      f.type.startsWith('image/') ? h('img', { src: URL.createObjectURL(f), alt: f.name }) : h('div', { class: 'icon' }, icon('file-earmark')),
      h('div', { class: 'name', title: f.name }, `${f.name} · ${fmt.size(f.size)}`),
      h('button', { type: 'button', class: 'btn btn-sm btn-light rm py-0 px-1', 'aria-label': `Remove ${f.name}`, onclick: () => { files.splice(i, 1); renderThumbs(); } }, '×'))));
  }
  function addFiles(list) {
    for (const f of list) {
      const ext = f.name.slice(f.name.lastIndexOf('.')).toLowerCase();
      if (!rules.allowed.includes(ext)) { toast(`${f.name}: file type not allowed.`, 'warning'); continue; }
      if (f.size > rules.maxFileMegabytes * 1048576) { toast(`${f.name}: larger than ${rules.maxFileMegabytes} MB.`, 'warning'); continue; }
      if (files.length >= rules.maxFilesPerTicket) { toast(`At most ${rules.maxFilesPerTicket} files.`, 'warning'); break; }
      files.push(f);
    }
    renderThumbs();
  }
  fileInput.addEventListener('change', () => { addFiles(fileInput.files); fileInput.value = ''; });
  const drop = h('div', { class: 'dropzone', tabindex: '0', role: 'button', onclick: () => fileInput.click(), onkeydown: (e) => { if (e.key === 'Enter' || e.key === ' ') fileInput.click(); } },
    icon('cloud-arrow-up', 'fs-3 d-block'), 'Drag screenshots or photos here, or tap to choose',
    h('div', { class: 'muted-sm' }, `Up to ${rules.maxFilesPerTicket} files, ${rules.maxFileMegabytes} MB each (${rules.allowed.join(' ')})`));
  drop.addEventListener('dragover', (e) => { e.preventDefault(); drop.classList.add('drag'); });
  drop.addEventListener('dragleave', () => drop.classList.remove('drag'));
  drop.addEventListener('drop', (e) => { e.preventDefault(); drop.classList.remove('drag'); addFiles(e.dataTransfer.files); });

  const titleIn = h('input', { class: 'form-control', name: 'title', required: true, minlength: 5, maxlength: 200, value: v.title, placeholder: 'e.g. Projector in LAB-101 shows "No Signal"' });
  const descIn = h('textarea', { class: 'form-control', name: 'description', rows: 6, required: true, minlength: 10, maxlength: 5000, placeholder: 'What happened, what you already tried, any error message.' });
  descIn.value = v.description || '';
  const catSel = select('category', [['', '— Select —'], ...CATEGORIES], v.category || (qrInfo?.asset?.asset.category), { required: true });
  const prioSel = select('priority', [['', '— Select —'], ...PRIORITIES], v.priority || 'Medium', { required: true });

  const form = h('form', { novalidate: false },
    qrBox,
    source === 'chat' ? h('div', { class: 'alert alert-info small' }, icon('robot', 'me-1'), 'Pre-filled from your chat with the assistant. The technician will also see the full conversation.') : null,
    source === 'offline' ? h('div', { class: 'alert alert-warning small d-flex justify-content-between align-items-center' },
      h('span', {}, icon('cloud-slash', 'me-1'), 'Restored a draft saved on this device.'),
      h('button', { type: 'button', class: 'btn btn-sm btn-outline-secondary', onclick: () => { localStorage.removeItem(DRAFT_KEY); location.reload(); } }, 'Discard')) : null,
    field('Title *', titleIn),
    h('div', { class: 'row' }, h('div', { class: 'col-md-6' }, field('Category *', catSel)), h('div', { class: 'col-md-6' }, field('Urgency / priority *', prioSel,
      'High = teaching is blocked; Critical = a whole lab or exam is affected.'))),
    h('div', { class: 'row' }, h('div', { class: 'col-md-6' }, field('Location', facilitySel)), h('div', { class: 'col-md-6' }, field('Device / asset', assetSel))),
    field('Description *', descIn),
    h('div', { class: 'mb-3' }, h('label', { class: 'form-label' }, 'Attachments'), drop, fileInput, thumbs),
    h('div', { class: 'd-flex gap-2' },
      h('button', { class: 'btn btn-brand', type: 'submit' }, icon('send', 'me-1'), 'Submit ticket'),
      h('a', { class: 'btn btn-light', href: '#/tickets' }, 'Cancel')));

  const saveDraft = () => {
    if (source === 'qr' || source === 'chat') return;
    const d = { title: titleIn.value, description: descIn.value, category: catSel.value, priority: prioSel.value, facilityId: facilitySel.value, assetId: assetSel.value };
    if (d.title || d.description) localStorage.setItem(DRAFT_KEY, JSON.stringify(d));
  };
  form.addEventListener('input', saveDraft);

  onSubmit(form, async () => {
    if (!form.reportValidity()) return;
    const body = {
      title: titleIn.value, description: descIn.value, category: catSel.value, priority: prioSel.value,
      facilityId: facilitySel.value ? Number(facilitySel.value) : null,
      assetId: assetSel.value ? Number(assetSel.value) : null,
      qrCode: qrInfo ? qrInfo.code : null,
      chatbotSessionId: source === 'chat' ? draft.chatbotSessionId : null,
    };
    if (!navigator.onLine) {
      localStorage.setItem(DRAFT_KEY, JSON.stringify(body));
      toast('You are offline. The ticket is saved on this device — submit it when you reconnect.', 'warning');
      return;
    }
    let ticket;
    try {
      // هنا يشتغل بعد ما المستخدم يضغط Submit في فورم التذكرة: نرسل التذكرة للسيرفر
      ticket = await api.post('/api/tickets', body);
    } catch (err) {
      if (err.status === 0) { localStorage.setItem(DRAFT_KEY, JSON.stringify(body)); toast('Saved on this device; we will retry when you are online.', 'warning'); return; }
      throw err;
    }
    localStorage.removeItem(DRAFT_KEY);
    sessionStorage.removeItem(CHAT_DRAFT_KEY);
    if (files.length) {
      const fd = new FormData();
      files.forEach((f) => fd.append('files', f));
      try { await api.upload(`/api/tickets/${ticket.summary.id}/attachments`, fd); } catch (err) { toast(`Ticket created, but attachments failed: ${err.message}`, 'warning'); }
    }
    toast(`Ticket ${ticket.summary.number} submitted.`);
    location.hash = `#/tickets/${ticket.summary.id}`;
  });

  mount(root, pageHeader('Submit a support ticket'),
    h('div', { class: 'row' }, h('div', { class: 'col-lg-8' }, card(null, form)),
      h('div', { class: 'col-lg-4' }, card('Faster help', h('div', { class: 'small' },
        h('p', {}, icon('robot', 'me-1 text-brand'), 'Common issues are often fixed in a minute by the ', h('a', { href: '#/chat' }, 'assistant'), '.'),
        h('p', { class: 'mb-0' }, icon('qr-code-scan', 'me-1 text-brand'), h('a', { href: '#/scan' }, 'Scan the QR label'), ' on the device or room door to fill the location automatically.'))))));
}

// ---------- Detail ----------

export async function ticketDetailView(root, params) {
  const id = params.id;
  let t = await api.get(`/api/tickets/${id}`);
  const technicians = auth.isTech ? await api.get('/api/users/technicians') : [];

  const render = () => {
    const s = t.summary;
    mount(root,
      h('div', { class: 'mb-2' }, h('a', { href: '#/tickets', class: 'small' }, icon('arrow-left'), ' Tickets')),
      h('div', { class: 'd-flex flex-wrap gap-2 align-items-center mb-1' },
        h('h1', { class: 'page-title me-2' }, s.title), badge('status', s.status), badge('prio', s.priority), s.status !== 'Closed' ? badge('sla', s.sla) : null),
      h('div', { class: 'text-muted small mb-3' }, `${s.number} · ${label(s.category)} · opened ${fmt.dt(s.createdAt)} by ${s.requester.fullName}`),
      h('div', { class: 'row g-3' },
        h('div', { class: 'col-lg-8' },
          card('Description', h('div', { class: 'note', style: 'white-space:pre-line' }, t.description)),
          t.resolutionSummary ? card('Resolution', h('div', { style: 'white-space:pre-line' }, t.resolutionSummary)) : null,
          actionsCard(),
          attachmentsCard(),
          t.chatTranscript ? card(h('span', {}, icon('robot', 'me-1'), 'Assistant conversation before this ticket'),
            h('div', { class: 'chat', style: 'max-height:320px' }, t.chatTranscript.map((m) => h('div', { class: `bubble ${m.sender === 'User' ? 'user' : 'bot'}` }, m.content)))) : null,
          card('History', h('ul', { class: 'timeline' }, t.updates.map((u) => h('li', {},
            h('div', { class: 'small' }, h('strong', {}, u.author.fullName), ' · ', describe(u), h('span', { class: 'text-muted' }, ` · ${fmt.dt(u.createdAt)}`)),
            u.note ? h('div', { class: 'note small text-body-secondary' }, u.note) : null))))),
        h('div', { class: 'col-lg-4' },
          card('Details', h('dl', { class: 'row small mb-0' },
            dt('Assignee', s.assignee?.fullName || 'Unassigned'),
            dt('Location', s.facility ? h('a', { href: `#/facilities/${s.facility.id}` }, `${s.facility.code} · ${s.facility.name}`) : '—'),
            dt('Asset', s.asset ? h('a', { href: `#/assets/${s.asset.id}` }, `${s.asset.tag} · ${s.asset.name}`, t.assetIdentifiedByQr ? h('span', { class: 'badge text-bg-light ms-1' }, icon('qr-code'), ' QR') : null) : '—'),
            dt('Response due', fmt.dt(t.responseDueAt)),
            dt('Resolution due', fmt.dt(s.resolutionDueAt)),
            dt('First response', fmt.dt(t.firstResponseAt)),
            dt('Resolved', fmt.dt(t.resolvedAt)),
            dt('Closed', fmt.dt(t.closedAt)),
            t.reopenCount ? dt('Reopened', `${t.reopenCount}×`) : null,
            t.bookingId ? dt('Booking', h('a', { href: `#/bookings/${t.bookingId}` }, 'Linked booking')) : null)),
          t.feedback ? card('Feedback', h('div', {}, h('div', { class: 'fs-5 text-warning' }, '★'.repeat(t.feedback.rating), h('span', { class: 'text-muted' }, '★'.repeat(5 - t.feedback.rating))),
            t.feedback.comment ? h('div', { class: 'small' }, t.feedback.comment) : null)) : null,
          auth.isTech ? card('Knowledge base', h('div', { class: 'small' },
            t.knowledgeCandidate ? h('p', {}, icon('star-fill', 'text-warning me-1'), 'Flagged as a knowledge-base candidate.') : h('p', {}, 'Solved something new? Flag it or write an article so the assistant can help next time.'),
            h('div', { class: 'd-flex gap-2 flex-wrap' },
              h('button', { class: 'btn btn-sm btn-outline-secondary', onclick: (e) => action(e.target, async () => { t = await api.post(`/api/tickets/${id}/knowledge-candidate?flag=${!t.knowledgeCandidate}`); render(); }) },
                t.knowledgeCandidate ? 'Remove flag' : 'Flag as candidate'),
              s.status === 'Resolved' || s.status === 'Closed' ? h('a', { class: 'btn btn-sm btn-outline-brand', href: `#/kb/new?ticket=${id}` }, 'Write article') : null))) : null)));
  };

  const dt = (k, v) => [h('dt', { class: 'col-5 text-muted fw-normal' }, k), h('dd', { class: 'col-7' }, v)];

  function describe(u) {
    switch (u.type) {
      case 'Created': return 'submitted the ticket';
      case 'Assignment': return u.toStatus && u.fromStatus !== u.toStatus ? `assigned (${label(u.fromStatus)} → ${label(u.toStatus)})` : 'changed the assignee';
      case 'StatusChange': return `${label(u.fromStatus)} → ${label(u.toStatus)}`;
      case 'Reopened': return 'reopened the ticket';
      case 'Attachment': return 'added attachments';
      case 'Feedback': return 'rated the service';
      default: return 'added a note';
    }
  }

  function actionsCard() {
    const s = t.summary;
    const buttons = [];
    if (auth.isTech && s.status !== 'Closed') {
      if (s.status !== 'Resolved') {
        buttons.push(h('button', { class: 'btn btn-outline-brand btn-sm', onclick: assign }, icon('person-check'), s.assignee ? ' Reassign' : ' Assign'));
      }
      for (const to of t.allowedTransitions) {
        const text = { Assigned: 'Mark assigned', InProgress: s.status === 'Resolved' ? 'Reopen (back to In Progress)' : 'Start work', Resolved: 'Resolve', Closed: 'Close' }[to] || to;
        buttons.push(h('button', { class: `btn btn-sm ${to === 'Resolved' ? 'btn-success' : 'btn-brand'}`, onclick: () => changeStatus(to) }, text));
      }
    }
    if (!auth.isTech && s.status === 'Resolved') {
      buttons.push(h('button', { class: 'btn btn-success btn-sm', onclick: feedback }, icon('star'), ' Confirm & rate'));
      buttons.push(h('button', { class: 'btn btn-outline-success btn-sm', onclick: (e) => action(e.target, async () => { t = await api.post(`/api/tickets/${id}/confirm`); toast('Thanks — ticket closed.'); render(); }) }, 'Confirm without rating'));
      buttons.push(h('button', { class: 'btn btn-outline-danger btn-sm', onclick: reopen }, icon('arrow-counterclockwise'), ' Still broken — reopen'));
    }
    if (!auth.isTech && s.status === 'Closed' && !t.feedback) {
      buttons.push(h('button', { class: 'btn btn-outline-warning btn-sm', onclick: feedback }, icon('star'), ' Rate the service'));
    }

    const noteForm = s.status !== 'Closed' ? onSubmit(h('form', { class: 'mt-3' },
      h('textarea', { class: 'form-control mb-2', name: 'note', rows: 2, required: true, maxlength: 2000, placeholder: auth.isTech ? 'Progress note visible to the requester…' : 'Add information for the technician…' }),
      h('button', { class: 'btn btn-sm btn-outline-secondary', type: 'submit' }, icon('chat-left-text'), ' Add note')),
    async (fd) => { t = await api.post(`/api/tickets/${id}/notes`, { note: fd.get('note') }); render(); }) : null;

    if (!buttons.length && !noteForm) return null;
    return card('Actions', [h('div', { class: 'd-flex flex-wrap gap-2' }, buttons), noteForm]);
  }

  function attachmentsCard() {
    const canAdd = t.summary.status !== 'Closed' && t.attachments.length < 5;
    const input = h('input', { type: 'file', multiple: true, class: 'form-control form-control-sm' });
    const grid = h('div', { class: 'thumbs' });
    for (const a of t.attachments) {
      const tile = h('a', { class: 'thumb text-decoration-none text-body', href: '#', title: a.fileName },
        h('div', { class: 'icon' }, icon(a.isImage ? 'image' : 'file-earmark')), h('div', { class: 'name' }, `${a.fileName} · ${fmt.size(a.sizeBytes)}`));
      tile.addEventListener('click', async (e) => {
        e.preventDefault();
        const blob = await api.blob(`/api/tickets/${id}/attachments/${a.id}${a.isImage ? '?inline=true' : ''}`);
        const url = URL.createObjectURL(blob);
        if (a.isImage) window.open(url, '_blank', 'noopener');
        else { const link = h('a', { href: url, download: a.fileName }); link.click(); }
        setTimeout(() => URL.revokeObjectURL(url), 60000);
      });
      grid.append(tile);
      if (a.isImage) {
        api.blob(`/api/tickets/${id}/attachments/${a.id}?inline=true`).then((b) => {
          tile.querySelector('.icon').replaceWith(h('img', { src: URL.createObjectURL(b), alt: a.fileName }));
        }).catch(() => {});
      }
    }
    const upload = canAdd ? h('div', { class: 'd-flex gap-2 mt-2' }, input,
      h('button', { class: 'btn btn-sm btn-outline-brand text-nowrap', onclick: (e) => action(e.target, async () => {
        if (!input.files.length) return;
        const fd = new FormData();
        [...input.files].forEach((f) => fd.append('files', f));
        t = await api.upload(`/api/tickets/${id}/attachments`, fd);
        toast('Uploaded.');
        render();
      }) }, icon('upload'), ' Upload')) : null;
    if (!t.attachments.length && !upload) return null;
    return card(`Attachments (${t.attachments.length}/5)`, [t.attachments.length ? grid : h('div', { class: 'text-muted small' }, 'No attachments.'), upload]);
  }

  async function assign() {
    const fd = await dialog('Assign ticket', [
      field('Technician', select('assigneeId', technicians.map((u) => [u.id, u.fullName]), t.summary.assignee?.id ?? technicians.find((u) => u.id === auth.user.id)?.id)),
      field('Note (optional)', h('textarea', { class: 'form-control', name: 'note', rows: 2 })),
    ], 'Assign');
    if (!fd) return;
    try { t = await api.post(`/api/tickets/${id}/assign`, { assigneeId: Number(fd.get('assigneeId')), note: fd.get('note') }); toast('Assigned.'); render(); } catch (err) { toast(err.message, 'danger'); }
  }

  async function changeStatus(to) {
    const body = [];
    if (to === 'Resolved') body.push(field('Resolution summary *', h('textarea', { class: 'form-control', name: 'resolutionSummary', rows: 4, required: true, minlength: 10 }),
      'What was wrong and what you did. Required for closure and used for reporting.'));
    body.push(field('Note (optional)', h('textarea', { class: 'form-control', name: 'note', rows: 2 })));
    const fd = await dialog(`Move to ${label(to)}`, body, 'Confirm', to === 'Resolved' ? 'success' : 'brand');
    if (!fd) return;
    try {
      t = await api.post(`/api/tickets/${id}/status`, { status: to, note: fd.get('note'), resolutionSummary: fd.get('resolutionSummary') });
      toast(`Ticket ${label(to)}.`);
      render();
    } catch (err) { toast(err.message, 'danger'); }
  }

  async function feedback() {
    const stars = h('div', { class: 'btn-group mb-3', role: 'group', 'aria-label': 'Rating' },
      [1, 2, 3, 4, 5].flatMap((n) => [
        h('input', { type: 'radio', class: 'btn-check', name: 'rating', id: `r${n}`, value: n, required: true, checked: n === 5 }),
        h('label', { class: 'btn btn-outline-warning', for: `r${n}` }, `${n}★`)]));
    const fd = await dialog('How was the service?', [stars, field('Comment (optional)', h('textarea', { class: 'form-control', name: 'comment', rows: 3, maxlength: 1000 }))], 'Submit');
    if (!fd) return;
    try { t = await api.post(`/api/tickets/${id}/feedback`, { rating: Number(fd.get('rating')), comment: fd.get('comment') }); toast('Thank you for your feedback!'); render(); } catch (err) { toast(err.message, 'danger'); }
  }

  async function reopen() {
    const fd = await dialog('Reopen ticket', [field('What is still wrong? *', h('textarea', { class: 'form-control', name: 'reason', rows: 3, required: true, minlength: 5 }))], 'Reopen', 'danger');
    if (!fd) return;
    try { t = await api.post(`/api/tickets/${id}/reopen`, { reason: fd.get('reason') }); toast('Ticket reopened.'); render(); } catch (err) { toast(err.message, 'danger'); }
  }

  render();
}

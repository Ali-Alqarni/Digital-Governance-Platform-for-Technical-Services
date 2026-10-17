import { api, auth } from '../api.js';
import { h, icon, mount, card, empty, field, select, onSubmit, toast, pageHeader, label, action, fmt, CATEGORIES } from '../ui.js';

export async function kbListView(root, _params, query) {
  const list = await api.get('/api/kb', { search: query.search, category: query.category, includeRetired: query.retired === 'true' });
  const form = h('form', { class: 'row g-2 mb-3' },
    h('div', { class: 'col-md-6' }, h('input', { class: 'form-control', name: 'search', placeholder: 'Describe a symptom, e.g. "projector no signal"', value: query.search })),
    h('div', { class: 'col-6 col-md-3' }, select('category', [['', 'Any category'], ...CATEGORIES], query.category)),
    h('div', { class: 'col-6 col-md-3 d-flex gap-2 align-items-center' },
      auth.isTech ? h('div', { class: 'form-check' }, h('input', { class: 'form-check-input', type: 'checkbox', id: 'ret', name: 'retired', value: 'true', checked: query.retired === 'true' }), h('label', { class: 'form-check-label small', for: 'ret' }, 'Retired')) : null,
      h('button', { class: 'btn btn-outline-brand', type: 'submit' }, icon('search'))));
  form.addEventListener('submit', (e) => {
    e.preventDefault();
    const p = new URLSearchParams();
    for (const [k, v] of new FormData(form).entries()) if (v) p.set(k, v);
    location.hash = `#/kb?${p}`;
  });

  mount(root,
    pageHeader('Knowledge base', auth.isTech ? h('a', { class: 'btn btn-brand', href: '#/kb/new' }, icon('plus-lg'), ' New article') : null),
    h('p', { class: 'text-muted small' }, 'The support assistant only suggests fixes documented here. Keep articles short, step-by-step, and reviewed.'),
    form,
    list.length ? list.map((a) => card(
      h('span', {}, a.title, a.isRetired ? h('span', { class: 'badge text-bg-secondary ms-2' }, 'Retired') : null),
      [
        h('ol', { class: 'small mb-2' }, a.steps.map((s) => h('li', {}, s))),
        h('div', { class: 'd-flex flex-wrap gap-2 muted-sm' },
          h('span', { class: 'badge text-bg-light' }, label(a.category)),
          a.keywords.slice(0, 8).map((k) => h('span', { class: 'badge text-bg-light fw-normal' }, k)),
          h('span', { class: 'ms-auto' }, icon('hand-thumbs-up'), ` ${a.helpfulCount} · `, icon('hand-thumbs-down'), ` ${a.notHelpfulCount} · v${a.version} · reviewed ${fmt.d(a.lastReviewedAt)}`)),
      ],
      { actions: auth.isTech ? h('div', { class: 'd-flex gap-1' },
        h('a', { class: 'btn btn-sm btn-light', href: `#/kb/${a.id}/edit` }, icon('pencil')),
        h('button', { class: 'btn btn-sm btn-light', title: a.isRetired ? 'Restore' : 'Retire', onclick: (e) => action(e.currentTarget, async () => {
          await api.post(`/api/kb/${a.id}/retire?retired=${!a.isRetired}`); toast(a.isRetired ? 'Restored.' : 'Retired.'); kbListView(root, _params, query);
        }) }, icon(a.isRetired ? 'arrow-counterclockwise' : 'archive'))) : null })) : empty('No articles found.', 'journal'));
}

export async function kbEditView(root, params, query) {
  const a = params.id ? await api.get(`/api/kb/${params.id}`) : null;
  let fromTicket = null;
  if (!a && query.ticket) fromTicket = await api.get(`/api/tickets/${query.ticket}`);

  const title = h('input', { class: 'form-control', name: 'title', required: true, minlength: 5, maxlength: 200, value: a?.title ?? fromTicket?.summary.title });
  const keywords = h('input', { class: 'form-control', name: 'keywords', required: true, value: a?.keywords.join(', '), placeholder: 'wifi, disconnect, kau-wireless' });
  const steps = h('textarea', { class: 'form-control', name: 'steps', rows: 8, required: true, minlength: 10 });
  steps.value = a ? a.steps.join('\n') : (fromTicket?.resolutionSummary ?? '');
  const category = select('category', CATEGORIES, a?.category ?? fromTicket?.summary.category);

  const form = onSubmit(h('form', {},
    fromTicket ? h('div', { class: 'alert alert-info small' }, `Drafting from ${fromTicket.summary.number}. Rewrite the resolution as steps a user can follow.`) : null,
    field('Title *', title),
    h('div', { class: 'row' }, h('div', { class: 'col-md-4' }, field('Category', category)), h('div', { class: 'col-md-8' }, field('Symptom keywords *', keywords, 'Comma-separated words users might type. Arabic keywords are supported.'))),
    field('Steps *', steps, 'One step per line.'),
    h('div', { class: 'd-flex gap-2' }, h('button', { class: 'btn btn-brand', type: 'submit' }, a ? 'Save (new version)' : 'Publish'), h('a', { class: 'btn btn-light', href: '#/kb' }, 'Cancel'))),
  async () => {
    const body = { title: title.value, symptomKeywords: keywords.value, steps: steps.value, category: category.value, sourceTicketId: fromTicket?.summary.id ?? null };
    if (a) await api.put(`/api/kb/${a.id}`, body); else await api.post('/api/kb', body);
    toast('Article saved.');
    location.hash = '#/kb';
  });

  mount(root, pageHeader(a ? `Edit article · v${a.version}` : 'New knowledge-base article'), card(null, form));
}

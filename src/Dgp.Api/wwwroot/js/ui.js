// DOM helpers. All user-supplied text goes through textContent (never innerHTML) to prevent XSS.

export function h(tag, attrs = {}, ...children) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === undefined || v === null || v === false) continue;
    if (k === 'class') el.className = v;
    else if (k === 'dataset') Object.assign(el.dataset, v);
    else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2).toLowerCase(), v);
    else if (k === 'value') el.value = v;
    else if (k === 'style') el.style.cssText = v; // CSSOM, so the strict CSP (no inline styles) still allows it
    else if (v === true) el.setAttribute(k, '');
    else el.setAttribute(k, v);
  }
  append(el, children);
  return el;
}

function append(el, children) {
  for (const c of children.flat(Infinity)) {
    if (c === null || c === undefined || c === false) continue;
    el.append(c instanceof Node ? c : document.createTextNode(String(c)));
  }
}

export const icon = (name, cls = '') => h('i', { class: `bi bi-${name} ${cls}`.trim(), 'aria-hidden': 'true' });

export function mount(root, ...children) {
  root.replaceChildren();
  append(root, children);
}

const LABELS = {
  InProgress: 'In Progress', NotReady: 'Not Ready', AcademicStaff: 'Academic Staff', TechnicalStaff: 'Technical Staff',
  LabPC: 'Lab PC', OnTrack: 'On track', AtRisk: 'At risk', ComputerLab: 'Computer Lab', LectureHall: 'Lecture Hall', MeetingRoom: 'Meeting Room',
};
export const label = (v) => LABELS[v] || v;

export const badge = (kind, value) => h('span', { class: `badge badge-${kind}-${value}` }, label(value));

// The interface is in English, so dates use an English Gregorian locale regardless of the browser
// language (an Arabic browser would otherwise mix Arabic month names into English screens).
const LOCALE = 'en-GB';
const dtf = new Intl.DateTimeFormat(LOCALE, { dateStyle: 'medium', timeStyle: 'short' });
const df = new Intl.DateTimeFormat(LOCALE, { weekday: 'short', day: 'numeric', month: 'short' });
const dmf = new Intl.DateTimeFormat(LOCALE, { day: 'numeric', month: 'short' });
const tf = new Intl.DateTimeFormat(LOCALE, { hour: '2-digit', minute: '2-digit' });
export const fmt = {
  dt: (s) => (s ? dtf.format(new Date(s)) : '—'),
  d: (s) => df.format(new Date(s)),
  dm: (s) => dmf.format(new Date(s)),
  t: (s) => tf.format(new Date(s)),
  ago(s) {
    const diff = (Date.now() - new Date(s).getTime()) / 1000;
    if (diff < 60) return 'just now';
    if (diff < 3600) return `${Math.floor(diff / 60)} min ago`;
    if (diff < 86400) return `${Math.floor(diff / 3600)} h ago`;
    return `${Math.floor(diff / 86400)} d ago`;
  },
  size: (b) => (b > 1048576 ? `${(b / 1048576).toFixed(1)} MB` : `${Math.max(1, Math.round(b / 1024))} KB`),
  num: (v, suffix = '') => (v === null || v === undefined ? '—' : `${v}${suffix}`),
};

export function toast(message, variant = 'success') {
  const el = h('div', { class: `toast align-items-center text-bg-${variant} border-0`, role: 'status' },
    h('div', { class: 'd-flex' },
      h('div', { class: 'toast-body' }, message),
      h('button', { type: 'button', class: 'btn-close btn-close-white me-2 m-auto', 'data-bs-dismiss': 'toast', 'aria-label': 'Close' })));
  document.getElementById('toasts').append(el);
  const t = new bootstrap.Toast(el, { delay: variant === 'danger' ? 6000 : 3500 });
  el.addEventListener('hidden.bs.toast', () => el.remove());
  t.show();
}

export const showError = (err) => toast(err?.message || String(err), 'danger');

export function card(title, body, { actions, flush = false } = {}) {
  return h('div', { class: 'card mb-3' },
    title ? h('div', { class: 'card-header d-flex justify-content-between align-items-center gap-2' }, h('span', {}, title), actions || null) : null,
    h('div', { class: flush ? '' : 'card-body' }, body));
}

export function pageHeader(title, ...actions) {
  return h('div', { class: 'd-flex flex-wrap justify-content-between align-items-center gap-2 mb-3' },
    h('h1', { class: 'page-title' }, title), h('div', { class: 'd-flex gap-2 flex-wrap' }, actions));
}

export const empty = (text, iconName = 'inbox') =>
  h('div', { class: 'text-center text-muted py-4' }, icon(iconName, 'fs-2 d-block mb-2'), text);

export const spinner = () => h('div', { class: 'text-center py-5' }, h('div', { class: 'spinner-border text-brand', role: 'status' }, h('span', { class: 'visually-hidden' }, 'Loading')));

/** Form field with label. `control` is an input/select/textarea element. */
export function field(labelText, control, help) {
  const id = control.id || `f-${Math.random().toString(36).slice(2, 9)}`;
  control.id = id;
  return h('div', { class: 'mb-3' },
    h('label', { class: 'form-label', for: id }, labelText),
    control,
    help ? h('div', { class: 'form-text' }, help) : null);
}

export function select(name, options, value, attrs = {}) {
  return h('select', { class: 'form-select', name, ...attrs },
    options.map((o) => {
      const [v, text] = Array.isArray(o) ? o : [o, label(o)];
      return h('option', { value: v, selected: String(v) === String(value ?? '') }, text);
    }));
}

/** Wraps an async submit handler: disables the button, shows errors, and re-enables. */
export function onSubmit(form, handler) {
  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    const btn = form.querySelector('[type=submit]');
    if (btn) btn.disabled = true;
    try { await handler(new FormData(form)); } catch (err) { showError(err); } finally { if (btn) btn.disabled = false; }
  });
  return form;
}

export async function action(btn, fn) {
  btn.disabled = true;
  try { await fn(); } catch (err) { showError(err); } finally { btn.disabled = false; }
}

/** Small modal dialog that resolves with the form data or null. */
export function dialog(title, bodyNodes, submitText = 'Save', variant = 'brand') {
  return new Promise((resolve) => {
    const form = h('form', {},
      h('div', { class: 'modal-header' }, h('h5', { class: 'modal-title' }, title), h('button', { type: 'button', class: 'btn-close', 'data-bs-dismiss': 'modal', 'aria-label': 'Close' })),
      h('div', { class: 'modal-body' }, bodyNodes),
      h('div', { class: 'modal-footer' },
        h('button', { type: 'button', class: 'btn btn-light', 'data-bs-dismiss': 'modal' }, 'Cancel'),
        h('button', { type: 'submit', class: `btn btn-${variant}` }, submitText)));
    const el = h('div', { class: 'modal fade', tabindex: '-1' }, h('div', { class: 'modal-dialog modal-dialog-centered' }, h('div', { class: 'modal-content' }, form)));
    document.body.append(el);
    const modal = new bootstrap.Modal(el);
    let result = null;
    form.addEventListener('submit', (e) => {
      e.preventDefault();
      if (!form.reportValidity()) return;
      result = new FormData(form);
      modal.hide();
    });
    el.addEventListener('hidden.bs.modal', () => { el.remove(); resolve(result); });
    modal.show();
  });
}

export const CATEGORIES = ['Network', 'Projector', 'LabPC', 'Printer', 'Login', 'Software', 'Facility', 'Other'];
export const PRIORITIES = ['Low', 'Medium', 'High', 'Critical'];
export const TICKET_STATUSES = ['New', 'Assigned', 'InProgress', 'Resolved', 'Closed'];
export const BOOKING_STATUSES = ['Requested', 'Approved', 'Rejected', 'Cancelled'];
export const READINESS = ['Ready', 'Degraded', 'NotReady'];

export const CATEGORY_ICONS = { Network: 'wifi', Projector: 'projector', LabPC: 'pc-display', Printer: 'printer', Login: 'key', Software: 'window-stack', Facility: 'building', Other: 'question-circle' };

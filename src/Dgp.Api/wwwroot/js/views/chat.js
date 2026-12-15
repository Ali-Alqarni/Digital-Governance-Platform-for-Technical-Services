import { api } from '../api.js';
import { h, icon, mount, card, toast, action, CATEGORY_ICONS, label } from '../ui.js';

const QUICK = ['Network', 'Projector', 'Login', 'Printer', 'LabPC'];
const QUICK_TEXT = {
  Network: 'Wi-Fi keeps disconnecting',
  Projector: 'Projector shows no signal',
  Login: 'I cannot log in to the portal',
  Printer: 'My print job does not come out',
  LabPC: 'The lab PC does not start',
};

/** AI troubleshooting chatbot with smart escalation (report 4.4.2, wireframe 4.17). */
export async function chatView(root, params, query) {
  let session = null;

  if (params.id) session = await api.get(`/api/chatbot/sessions/${params.id}`);
  else if (query.qr) {
    // إذا المستخدم جا من مسح QR، نفتح محادثة ونرسل معها كود الجهاز، عشان البوت يعرف الجهاز والمعمل من البداية
    session = await api.post('/api/chatbot/sessions', { qrCode: query.qr });
    history.replaceState(null, '', `#/chat/${session.id}`);
  }

  if (!session) return renderStart();
  render();

  function renderStart() {
    mount(root,
      h('h1', { class: 'page-title mb-1' }, icon('robot', 'me-2 text-brand'), 'Support assistant'),
      h('p', { class: 'text-muted' }, 'Tell the assistant what is wrong. It suggests documented fixes, and if they don\'t work it prepares a ticket for you with everything already filled in.'),
      card('What do you need help with?', h('div', {},
        h('div', { class: 'row g-2 mb-3' }, QUICK.map((c) => h('div', { class: 'col-6 col-md' },
          h('button', { class: 'quick-action w-100 border-0', onclick: (e) => action(e.currentTarget, () => start(c, QUICK_TEXT[c])) }, icon(CATEGORY_ICONS[c]), h('span', {}, label(c)))))),
        h('button', { class: 'btn btn-brand', onclick: (e) => action(e.target, () => start(null)) }, icon('chat-dots', 'me-1'), 'Describe something else'),
        h('a', { class: 'btn btn-link', href: '#/scan' }, icon('qr-code-scan', 'me-1'), 'Scan the device first'))));
  }

  async function start(category, firstMessage) {
    session = await api.post('/api/chatbot/sessions', { category });
    history.replaceState(null, '', `#/chat/${session.id}`);
    if (firstMessage) session = await api.post(`/api/chatbot/sessions/${session.id}/messages`, { message: firstMessage });
    render();
  }

  function render() {
    const s = session;
    const log = h('div', { class: 'chat', id: 'chatlog' }, s.messages.map((m) => h('div', { class: `bubble ${m.sender === 'User' ? 'user' : 'bot'}` }, m.content)));
    const typing = h('div', { class: 'bubble bot d-none' }, h('span', { class: 'spinner-grow spinner-grow-sm me-1' }), 'Thinking…');
    log.append(typing);

    const input = h('input', { class: 'form-control', name: 'message', maxlength: 2000, required: true, placeholder: 'Describe the problem…', autocomplete: 'off', 'aria-label': 'Message' });
    const send = h('button', { class: 'btn btn-brand', type: 'submit', 'aria-label': 'Send' }, icon('send'));
    const form = h('form', { class: 'input-group mt-2' }, input, send);
    form.addEventListener('submit', async (e) => {
      e.preventDefault();
      const text = input.value.trim();
      if (!text) return;
      input.value = '';
      log.insertBefore(h('div', { class: 'bubble user' }, text), typing);
      typing.classList.remove('d-none');
      log.scrollTop = log.scrollHeight;
      send.disabled = true;
      try { session = await api.post(`/api/chatbot/sessions/${s.id}/messages`, { message: text }); render(); }
      catch (err) { typing.classList.add('d-none'); toast(err.message, 'danger'); }
      finally { send.disabled = false; }
    });

    const open = s.outcome === 'Open';
    const feedbackBar = s.awaitingFeedback ? h('div', { class: 'd-flex flex-wrap gap-2 mt-2' },
      h('button', { class: 'btn btn-success', onclick: (e) => action(e.target, async () => { session = await api.post(`/api/chatbot/sessions/${s.id}/feedback`, { solved: true }); render(); }) }, icon('hand-thumbs-up', 'me-1'), 'Yes, it\'s fixed'),
      h('button', { class: 'btn btn-outline-secondary', onclick: (e) => action(e.target, async () => { session = await api.post(`/api/chatbot/sessions/${s.id}/feedback`, { solved: false }); render(); }) }, icon('hand-thumbs-down', 'me-1'), 'No, still broken')) : null;

    const escalate = open && s.messages.some((m) => m.sender === 'User') ? h('button', { class: 'btn btn-outline-danger', onclick: (e) => action(e.target, async () => {
      const draft = await api.post(`/api/chatbot/sessions/${s.id}/escalate`);
      sessionStorage.setItem('dgp.ticketDraft', JSON.stringify(draft));
      location.hash = '#/tickets/new?from=chat';
    }) }, icon('ticket-detailed', 'me-1'), 'Create ticket') : null;

    const context = s.asset || s.facility ? h('div', { class: 'small text-muted mb-2' }, icon('geo-alt', 'me-1'),
      s.asset ? `${s.asset.name} (${s.asset.tag})` : '', s.asset && s.facility ? ' · ' : '', s.facility ? s.facility.name : '') : null;

    mount(root,
      h('div', { class: 'd-flex justify-content-between align-items-center mb-2' },
        h('h1', { class: 'page-title' }, icon('robot', 'me-2 text-brand'), 'Support assistant'),
        h('a', { class: 'btn btn-sm btn-light', href: '#/chat', onclick: () => { session = null; } }, icon('plus'), ' New chat')),
      context,
      card(null, [
        log,
        open ? [feedbackBar, form, h('div', { class: 'd-flex justify-content-between align-items-center mt-2' },
          h('span', { class: 'muted-sm' }, s.aiPowered ? 'AI-assisted answers grounded in the TEU knowledge base.' : 'Answers come from the TEU knowledge base.'),
          escalate)] : null,
        s.outcome === 'Resolved' ? h('div', { class: 'alert alert-success mt-2 mb-0' }, icon('check-circle', 'me-1'), 'Resolved without a ticket. ', h('a', { href: '#/chat', onclick: () => { session = null; } }, 'Start another chat')) : null,
        s.outcome === 'Escalated' ? h('div', { class: 'alert alert-info mt-2 mb-0' }, 'This chat was turned into a ticket. ', s.ticketId ? h('a', { href: `#/tickets/${s.ticketId}` }, 'Open ticket') : null) : null,
      ]));
    log.scrollTop = log.scrollHeight;
    if (open) input.focus();
  }
}

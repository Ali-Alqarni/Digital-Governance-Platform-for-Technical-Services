// System test of the running platform over HTTP (report Chapter 6, Table 6.4), plus response-time measurements.
// It creates tickets, bookings and chats, so run it against an isolated schema, never the demo data (see README).
// Usage: node tests/system/e2e.mjs [baseUrl]   (Node.js 18+; default http://localhost:5080)
// Writes results.json next to this script.
import fs from 'fs';

const BASE = process.argv[2] ?? 'http://localhost:5080';
const seed = fs.readFileSync(new URL('../../src/Dgp.Api/Data/SeedData.cs', import.meta.url), 'utf8');
const PASS = seed.match(/DemoPassword\s*=\s*"([^"]+)"/)[1];

const results = [];
let current = null;
function tc(id, title, fr) { current = { id, title, fr, steps: [], pass: true }; results.push(current); }
function check(ok, what) { current.steps.push({ ok: !!ok, what }); if (!ok) current.pass = false; }

async function call(token, method, path, body, raw) {
  const headers = {};
  if (token) headers.Authorization = `Bearer ${token}`;
  let payload;
  if (raw) payload = raw;
  else if (body !== undefined) { headers['Content-Type'] = 'application/json'; payload = JSON.stringify(body); }
  const t0 = performance.now();
  const r = await fetch(BASE + path, { method, headers, body: payload });
  const ms = performance.now() - t0;
  const text = await r.text();
  let json = null; try { json = JSON.parse(text); } catch { /* not json */ }
  return { status: r.status, json, text, headers: r.headers, ms };
}
const login = async (u, p = PASS) => call(null, 'POST', '/api/auth/login', { username: u, password: p });

const tomorrow = (h) => { const d = new Date(); d.setUTCDate(d.getUTCDate() + 2); d.setUTCHours(h, 0, 0, 0); return d.toISOString(); };

// ---------------- Authentication and access control
tc('ST-01', 'Login with valid credentials for each role', 'FR1, FR2');
const tok = {};
for (const [u, role] of [['student1', 'Student'], ['student2', 'Student'], ['academic1', 'AcademicStaff'], ['tech1', 'TechnicalStaff']]) {
  const r = await login(u);
  check(r.status === 200 && r.json?.token && r.json.user.role === role, `${u} -> 200 with role ${role}`);
  tok[u] = r.json?.token;
}

tc('ST-02', 'Login with a wrong password or unknown user is rejected with one generic message', 'FR1, NFR1');
const bad1 = await login('tech1', 'wrong-password'); const bad2 = await login('nobody', 'whatever');
check(bad1.status === 401 && bad2.status === 401, 'both return 401');
check(bad1.json?.detail === bad2.json?.detail, 'same message for both cases');

tc('ST-03', 'API rejects requests without a token', 'FR1');
check((await call(null, 'GET', '/api/tickets')).status === 401, 'GET /api/tickets without token -> 401');

tc('ST-04', 'Role-based access: students cannot open technical-staff functions', 'FR3');
check((await call(tok.student1, 'GET', '/api/reports/dashboard')).status === 403, 'student -> dashboard 403');
check((await call(tok.student1, 'GET', '/api/audit')).status === 403, 'student -> audit log 403');
check((await call(tok.student1, 'POST', '/api/kb', { title: 'x' })).status === 403, 'student -> create KB article 403');

// ---------------- Ticket lifecycle
tc('ST-05', 'Ticket submission rejects missing required fields', 'FR5');
const invalid = await call(tok.student1, 'POST', '/api/tickets', { title: 'Hi', description: 'short' });
check(invalid.status === 400, 'missing category/priority and short text -> 400');

tc('ST-06', 'Student submits a valid ticket; system assigns number, status and SLA due dates', 'FR4, FR5, FR7');
const created = await call(tok.student1, 'POST', '/api/tickets', {
  title: 'Projector in LAB-201 shows no signal', description: 'The projector turns on but shows No Signal from the PC.',
  category: 'Projector', priority: 'High', facilityId: 1,
});
const T = created.json?.summary;
check(created.status === 201, 'POST /api/tickets -> 201');
check(/^TCK-\d{4}-\d{5}$/.test(T?.number ?? ''), `ticket number ${T?.number}`);
check(T?.status === 'New', 'status New');
check(created.json?.responseDueAt && T?.resolutionDueAt, 'response and resolution due dates set');

tc('ST-07', 'Attachments: valid image accepted, disguised file rejected', 'FR6, NFR1');
const png = Buffer.from('89504E470D0A1A0A0000000D49484452000000010000000108060000001F15C4890000000D4944415478DA6364F8FF3F0005FE02FEA7D605F10000000049454E44AE426082', 'hex');
const fd1 = new FormData(); fd1.append('files', new Blob([png], { type: 'image/png' }), 'screen.png');
const up1 = await call(tok.student1, 'POST', `/api/tickets/${T.id}/attachments`, undefined, fd1);
check(up1.status === 200 && up1.json?.attachments?.length === 1, 'real PNG -> stored');
const fd2 = new FormData(); fd2.append('files', new Blob(['MZ this is not an image'], { type: 'image/png' }), 'fake.png');
const up2 = await call(tok.student1, 'POST', `/api/tickets/${T.id}/attachments`, undefined, fd2);
check(up2.status === 400, 'text renamed to .png -> 400');
const fd3 = new FormData(); fd3.append('files', new Blob(['x'], { type: 'application/octet-stream' }), 'tool.exe');
check((await call(tok.student1, 'POST', `/api/tickets/${T.id}/attachments`, undefined, fd3)).status === 400, '.exe -> 400');

tc('ST-08', 'Requesters cannot see tickets that belong to others', 'FR3, FR9');
check((await call(tok.student2, 'GET', `/api/tickets/${T.id}`)).status === 404, 'student2 opens student1 ticket -> 404');
const list2 = await call(tok.student2, 'GET', '/api/tickets?pageSize=100');
check(list2.status === 200 && !list2.json.items.some((x) => x.id === T.id), 'ticket not in student2 list');

tc('ST-09', 'Technical staff assigns the ticket', 'FR11, FR25');
const techs = await call(tok.tech1, 'GET', '/api/users/technicians');
const tech1Id = techs.json?.find((u) => u.username === 'tech1')?.id ?? techs.json?.[0]?.id;
const asg = await call(tok.tech1, 'POST', `/api/tickets/${T.id}/assign`, { assigneeId: tech1Id, note: 'Taking this one.' });
check(asg.status === 200 && asg.json.summary.status === 'Assigned' && asg.json.summary.assignee?.id === tech1Id, 'status Assigned to tech1');

tc('ST-10', 'Lifecycle rules: invalid transition and resolution without summary are rejected', 'FR8, FR13');
check((await call(tok.tech1, 'POST', `/api/tickets/${T.id}/status`, { status: 'Closed' })).status === 409, 'Assigned -> Closed -> 409');
check((await call(tok.tech1, 'POST', `/api/tickets/${T.id}/status`, { status: 'Resolved' })).status === 400, 'Resolved without summary -> 400');
check((await call(tok.student1, 'POST', `/api/tickets/${T.id}/status`, { status: 'InProgress' })).status === 403, 'requester cannot change status -> 403');

tc('ST-11', 'Progress update is visible to the requester in the ticket history', 'FR10, FR12');
await call(tok.tech1, 'POST', `/api/tickets/${T.id}/status`, { status: 'InProgress', note: 'Checking the HDMI switcher.' });
const seen = await call(tok.student1, 'GET', `/api/tickets/${T.id}`);
check(seen.json?.summary.status === 'InProgress', 'requester sees In Progress');
check(seen.json?.updates.some((u) => u.note?.includes('HDMI switcher')), 'requester sees the technician note');

tc('ST-12', 'Resolve with summary, requester confirms closure and rates the service', 'FR13, FR14');
const res = await call(tok.tech1, 'POST', `/api/tickets/${T.id}/status`, { status: 'Resolved', resolutionSummary: 'Replaced the faulty HDMI cable at the lectern.' });
check(res.status === 200 && res.json.summary.status === 'Resolved' && res.json.resolvedAt, 'Resolved with timestamp');
const conf = await call(tok.student1, 'POST', `/api/tickets/${T.id}/confirm`);
check(conf.status === 200 && conf.json.summary.status === 'Closed' && conf.json.closedAt, 'Closed with timestamp');
const fb = await call(tok.student1, 'POST', `/api/tickets/${T.id}/feedback`, { rating: 5, comment: 'Quick fix' });
check(fb.status === 200 && fb.json.feedback?.rating === 5, 'feedback stored');

tc('ST-13', 'Reopen a resolved ticket with a reason', 'FR8');
const T2 = (await call(tok.student1, 'POST', '/api/tickets', { title: 'Lab PC seat 3 freezes', description: 'The PC freezes after a few minutes of use.', category: 'LabPC', priority: 'Medium' })).json.summary;
await call(tok.tech1, 'POST', `/api/tickets/${T2.id}/assign`, { assigneeId: tech1Id });
await call(tok.tech1, 'POST', `/api/tickets/${T2.id}/status`, { status: 'Resolved', resolutionSummary: 'Cleaned the fan and updated drivers.' });
const reo = await call(tok.student1, 'POST', `/api/tickets/${T2.id}/reopen`, { reason: 'It froze again this morning.' });
check(reo.status === 200 && reo.json.summary.status === 'InProgress' && reo.json.reopenCount === 1, 'back to In Progress, reopen count 1');

tc('ST-14', 'In-app notifications are created for status changes', 'FR23');
const notes = await call(tok.student1, 'GET', '/api/notifications');
const items = notes.json?.items ?? notes.json;
check(notes.status === 200 && Array.isArray(items) && items.some((n) => (n.title ?? '').includes(T.number)), 'student has a notification about the ticket');

tc('ST-15', 'Search and filters on tickets', 'FR24');
const f1 = await call(tok.tech1, 'GET', `/api/tickets?status=Closed&category=Projector&pageSize=100`);
check(f1.json?.items.every((x) => x.status === 'Closed' && x.category === 'Projector') && f1.json.items.some((x) => x.id === T.id), 'status+category filter');
const f2 = await call(tok.tech1, 'GET', `/api/tickets?search=${encodeURIComponent('HDMI')}&pageSize=100`);
check(f2.status === 200, 'free-text search returns 200');

// ---------------- Bookings
tc('ST-16', 'Academic staff requests a booking', 'FR15, FR16, FR19');
const b1 = await call(tok.academic1, 'POST', '/api/bookings', { facilityId: 2, startAt: tomorrow(9), endAt: tomorrow(11), purpose: 'CPIS-499 demo rehearsal', attendees: 20 });
check(b1.status === 200 || b1.status === 201, 'POST /api/bookings accepted');
check(b1.json?.status === 'Requested' && /^BKG-\d{4}-\d{5}$/.test(b1.json?.number ?? ''), `status Requested, number ${b1.json?.number}`);
check((await call(tok.student1, 'POST', '/api/bookings', { facilityId: 2, startAt: tomorrow(13), endAt: tomorrow(14), purpose: 'Study' })).status === 403, 'student cannot request -> 403');

tc('ST-17', 'Technical staff approves with a recorded reason', 'FR20');
const dec = await call(tok.tech1, 'POST', `/api/bookings/${b1.json.id}/decision`, { approve: true, reason: 'Lab is free and ready.' });
check(dec.status === 200 && dec.json.status === 'Approved' && dec.json.decisionReason === 'Lab is free and ready.', 'Approved with reason');

tc('ST-18', 'Overlapping booking for the same facility is blocked', 'FR18');
const clash = await call(tok.academic1, 'POST', '/api/bookings', { facilityId: 2, startAt: tomorrow(10), endAt: tomorrow(12), purpose: 'Overlapping session' });
check(clash.status === 409, 'overlapping request -> 409');
const adj = await call(tok.academic1, 'POST', '/api/bookings', { facilityId: 2, startAt: tomorrow(11), endAt: tomorrow(12), purpose: 'Back-to-back session' });
check(adj.status === 200 || adj.status === 201, 'back-to-back booking (starts when the other ends) is allowed');

tc('ST-19', 'Calendar shows approved bookings', 'FR17');
const from = new Date(); const to = new Date(Date.now() + 7 * 86400000);
const cal = await call(tok.student1, 'GET', `/api/bookings/calendar?from=${from.toISOString()}&to=${to.toISOString()}`);
check(cal.status === 200 && cal.json.some((e) => e.id === b1.json.id && e.status === 'Approved'), 'approved booking in calendar');
check(cal.json.find((e) => e.id === b1.json.id)?.purpose == null, "other people's purpose hidden from students");

tc('ST-20', 'Modification and cancellation keep the booking history', 'FR21');
const mod = await call(tok.academic1, 'PUT', `/api/bookings/${adj.json.id}`, { facilityId: 2, startAt: tomorrow(12), endAt: tomorrow(13), purpose: 'Back-to-back session (moved)' });
check(mod.status === 200, 'modify -> 200');
const can = await call(tok.academic1, 'POST', `/api/bookings/${adj.json.id}/cancel`, { reason: 'Session cancelled' });
check(can.status === 200 && can.json.status === 'Cancelled', 'cancel -> Cancelled');
const hist = await call(tok.academic1, 'GET', `/api/bookings/${adj.json.id}`);
check((hist.json?.history?.length ?? 0) >= 3, `history entries: ${hist.json?.history?.length}`);

tc('ST-21', 'Rejection requires and stores a reason', 'FR20');
const b3 = await call(tok.academic1, 'POST', '/api/bookings', { facilityId: 3, startAt: tomorrow(14), endAt: tomorrow(15), purpose: 'Extra lab' });
check((await call(tok.tech1, 'POST', `/api/bookings/${b3.json.id}/decision`, { approve: false, reason: '' })).status === 400, 'empty reason -> 400');
const rej = await call(tok.tech1, 'POST', `/api/bookings/${b3.json.id}/decision`, { approve: false, reason: 'Maintenance planned.' });
check(rej.json?.status === 'Rejected' && rej.json.decisionReason === 'Maintenance planned.', 'Rejected with reason');

// ---------------- Readiness
tc('ST-22', 'Facility readiness updates are validated and logged', 'FR26');
check((await call(tok.tech1, 'POST', '/api/facilities/4/readiness', { status: 'NotReady' })).status === 400, 'Not Ready without a note -> 400');
const rd = await call(tok.tech1, 'POST', '/api/facilities/4/readiness', { status: 'NotReady', note: 'Air conditioning failure.' });
check(rd.status === 200 && rd.json.readiness === 'NotReady', 'Not Ready with note -> 200');
const fdet = await call(tok.tech1, 'GET', '/api/facilities/4');
check(fdet.json?.readinessHistory?.some((h) => h.note === 'Air conditioning failure.'), 'readiness history entry');
await call(tok.tech1, 'POST', '/api/facilities/4/readiness', { status: 'Ready', note: 'Fixed.' });

// ---------------- Chatbot and QR
tc('ST-23', 'Assistant suggests a knowledge-base fix for a known problem', 'FR27');
const s = await call(tok.student1, 'POST', '/api/chatbot/sessions', {});
const m = await call(tok.student1, 'POST', `/api/chatbot/sessions/${s.json.id}/messages`, { message: 'The wifi keeps disconnecting on my laptop' });
check(m.status === 200 && m.json.currentArticle && m.json.awaitingFeedback, `suggested: ${m.json?.currentArticle?.title}`);

tc('ST-24', 'Unresolved chat escalates into a pre-filled ticket linked to the session', 'FR28');
await call(tok.student1, 'POST', `/api/chatbot/sessions/${s.json.id}/feedback`, { solved: false });
const draft = await call(tok.student1, 'POST', `/api/chatbot/sessions/${s.json.id}/escalate`);
check(draft.status === 200 && draft.json.description.includes('Fixes already tried'), 'draft lists the fixes already tried');
check(draft.json?.category === 'Network', `draft category ${draft.json?.category}`);
const fromChat = await call(tok.student1, 'POST', '/api/tickets', { title: draft.json.title, description: draft.json.description, category: draft.json.category, priority: draft.json.priority, chatbotSessionId: s.json.id });
check(fromChat.status === 201 && (fromChat.json.chatTranscript?.length ?? 0) > 0, 'ticket created with the chat transcript');

tc('ST-25', 'QR code resolves to an asset and fills it into a new ticket', 'FR29');
const qr = await call(tok.student1, 'GET', '/api/qr/a-prj-101');
check(qr.status === 200, 'GET /api/qr/a-prj-101 -> 200');
const qt = await call(tok.student1, 'POST', '/api/tickets', { title: 'Projector lamp flickers', description: 'The projector image flickers every few seconds.', category: 'Projector', priority: 'Low', qrCode: 'a-prj-101' });
check(qt.status === 201 && qt.json.summary.asset?.tag === 'PRJ-101' && qt.json.assetIdentifiedByQr, 'asset PRJ-101 and location filled from QR');
check((await call(tok.student1, 'GET', '/api/qr/does-not-exist')).status === 404, 'unknown code -> 404');

// ---------------- Reporting, audit, security, PWA
tc('ST-26', 'Dashboard is computed from live records', 'FR22');
const dash = await call(tok.tech1, 'GET', '/api/reports/dashboard');
check(dash.status === 200 && dash.json.ticketsCreated > 0 && dash.json.slaCompliancePercent != null, `tickets ${dash.json?.ticketsCreated}, SLA ${dash.json?.slaCompliancePercent}%`);
check(dash.json?.conflictAttempts >= 1, 'blocked booking conflict counted');

tc('ST-27', 'Key actions are written to the audit log', 'NFR2');
const audit = await call(tok.tech1, 'GET', '/api/audit?pageSize=200');
const actions = new Set((audit.json?.items ?? audit.json ?? []).map((a) => a.action));
for (const a of ['auth.login', 'auth.login_failed', 'ticket.create', 'booking.approve', 'booking.conflict', 'facility.readiness', 'chatbot.escalate'])
  check(actions.has(a), `audit contains ${a}`);

tc('ST-28', 'Security headers are sent with every response', 'NFR1');
const h = (await call(null, 'GET', '/')).headers;
check(h.get('content-security-policy')?.includes("default-src 'self'"), 'Content-Security-Policy');
check(h.get('x-frame-options') === 'DENY' && h.get('x-content-type-options') === 'nosniff', 'X-Frame-Options and X-Content-Type-Options');

tc('ST-29', 'Progressive Web App files are served', 'FR30');
const man = await call(null, 'GET', '/manifest.webmanifest');
check(man.status === 200 && man.json?.display, 'web manifest');
check((await call(null, 'GET', '/sw.js')).status === 200, 'service worker');

// ---------------- Response times
const perf = [];
async function measure(name, fn, n = 100) {
  for (let i = 0; i < 10; i++) await fn();
  const t = [];
  for (let i = 0; i < n; i++) { const r = await fn(); if (r.status >= 400) throw new Error(`${name} ${r.status}`); t.push(r.ms); }
  t.sort((a, b) => a - b);
  const q = (p) => t[Math.min(t.length - 1, Math.floor(p * t.length))];
  perf.push({ name, n, median: q(0.5), p95: q(0.95), max: t[t.length - 1] });
}
await measure('Login', () => login('student1'));
await measure('Ticket queue (25 per page)', () => call(tok.tech1, 'GET', '/api/tickets'));
await measure('Ticket detail', () => call(tok.tech1, 'GET', `/api/tickets/${T.id}`));
await measure('Booking calendar (7 days)', () => call(tok.academic1, 'GET', `/api/bookings/calendar?from=${from.toISOString()}&to=${to.toISOString()}`));
await measure('Knowledge-base search', () => call(tok.student1, 'GET', '/api/kb?search=projector'));
await measure('QR code lookup', () => call(tok.student1, 'GET', '/api/qr/a-prj-101'));
await measure('Operations dashboard', () => call(tok.tech1, 'GET', '/api/reports/dashboard'));
await measure('Submit ticket', () => call(tok.student1, 'POST', '/api/tickets', { title: 'Load test ticket', description: 'Generated by the response-time test.', category: 'Other', priority: 'Low' }), 50);

// Concurrent load: 20 simulated users each open the queue 10 times.
const conc = [];
const t0 = performance.now();
await Promise.all(Array.from({ length: 20 }, async () => {
  for (let i = 0; i < 10; i++) { const r = await call(tok.tech1, 'GET', '/api/tickets'); conc.push({ ms: r.ms, ok: r.status === 200 }); }
}));
const wall = performance.now() - t0;
conc.sort((a, b) => a.ms - b.ms);
const load = { users: 20, requests: conc.length, errors: conc.filter((c) => !c.ok).length, median: conc[Math.floor(conc.length / 2)].ms,
  p95: conc[Math.floor(conc.length * 0.95)].ms, throughput: conc.length / (wall / 1000) };

const out = { when: new Date().toISOString(), base: BASE, results, perf, load };
fs.writeFileSync(new URL('./results.json', import.meta.url), JSON.stringify(out, null, 2));
for (const r of results) console.log(r.pass ? 'PASS' : 'FAIL', r.id, r.title, r.pass ? '' : JSON.stringify(r.steps.filter((s) => !s.ok)));
const passed = results.filter((r) => r.pass).length;
console.log('passed', passed, '/', results.length, 'checks', results.flatMap((r) => r.steps).length);
console.log('\nResponse times (ms): median, 95th percentile, max');
for (const p of perf) console.log(p.name.padEnd(30), p.median.toFixed(1), p.p95.toFixed(1), p.max.toFixed(1));
console.log(load);
if (passed !== results.length) process.exitCode = 1;

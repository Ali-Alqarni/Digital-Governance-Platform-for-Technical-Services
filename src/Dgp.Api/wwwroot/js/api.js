// Thin client for the REST API. The JWT is kept in sessionStorage by default (cleared when the
// browser closes) or localStorage when the user ticks "keep me signed in" on a personal phone.

const TOKEN_KEY = 'dgp.token';
const USER_KEY = 'dgp.user';

function store() {
  try {
    return localStorage.getItem(TOKEN_KEY) ? localStorage : sessionStorage;
  } catch { return sessionStorage; }
}

export const auth = {
  get token() { try { return store().getItem(TOKEN_KEY); } catch { return null; } },
  get user() {
    try { return JSON.parse(store().getItem(USER_KEY) || 'null'); } catch { return null; }
  },
  save(result, remember) {
    const s = remember ? localStorage : sessionStorage;
    this.clear();
    s.setItem(TOKEN_KEY, result.token);
    s.setItem(USER_KEY, JSON.stringify(result.user));
  },
  clear() {
    for (const s of [localStorage, sessionStorage]) {
      try { s.removeItem(TOKEN_KEY); s.removeItem(USER_KEY); } catch { /* storage blocked */ }
    }
  },
  get role() { return this.user?.role; },
  get isTech() { return this.role === 'TechnicalStaff'; },
  get isAcademic() { return this.role === 'AcademicStaff'; },
  get isRequester() { return this.role === 'Student' || this.role === 'AcademicStaff'; },
};

export class ApiError extends Error {
  constructor(status, message, errors) {
    super(message);
    this.status = status;
    this.errors = errors;
  }
}

async function request(method, url, body, { raw = false } = {}) {
  const headers = {};
  // كل طلب يطلع من الواجهة للسيرفر، نلصق معه التوكن عشان السيرفر يعرف مين المستخدم
  if (auth.token) headers.Authorization = `Bearer ${auth.token}`;
  let payload;
  if (body instanceof FormData) payload = body;
  else if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
    payload = JSON.stringify(body);
  }

  let res;
  try {
    res = await fetch(url, { method, headers, body: payload });
  } catch {
    throw new ApiError(0, 'Cannot reach the server. Check your connection.');
  }

  if (res.status === 401 && !url.endsWith('/api/auth/login')) {
    auth.clear();
    location.hash = '#/login';
    throw new ApiError(401, 'Your session has expired. Please sign in again.');
  }
  if (raw) {
    if (!res.ok) throw new ApiError(res.status, `Request failed (${res.status}).`);
    return res;
  }
  if (res.status === 204) return null;

  const data = await res.json().catch(() => null);
  if (!res.ok) {
    let message = data?.detail || data?.title || `Request failed (${res.status}).`;
    if (data?.errors) message = Object.values(data.errors).flat().join(' ');
    if (res.status === 429) message = 'Too many requests. Please wait a moment and try again.';
    throw new ApiError(res.status, message, data?.errors);
  }
  return data;
}

function qs(params = {}) {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '' && v !== false) p.set(k, v);
  }
  const s = p.toString();
  return s ? `?${s}` : '';
}

export const api = {
  get: (url, params) => request('GET', url + qs(params)),
  post: (url, body) => request('POST', url, body ?? {}),
  put: (url, body) => request('PUT', url, body),
  upload: (url, formData) => request('POST', url, formData),
  blob: async (url) => (await request('GET', url, undefined, { raw: true })).blob(),
};

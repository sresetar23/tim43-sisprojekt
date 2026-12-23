class ApiError extends Error {
  constructor(message, status = 0, errors = null) {
    super(message);
    this.status = status;
    this.errors = errors;
  }
}

window.onUnauthorized = null;

async function request(path, options = {}) {
  let response;
  try {
    response = await fetch(window.API_BASE + path, { credentials: 'include', ...options });
  } catch {
    throw new ApiError(
      `Nije moguće spojiti se na API (${window.API_BASE || location.origin}). Je li backend pokrenut?`);
  }

  if (!response.ok) {
    let body = null;
    try { body = await response.json(); } catch { }

    if (response.status === 401 && !path.startsWith('/api/auth/')) {
      window.onUnauthorized?.();
    }

    const message = body?.message
      || (body?.errors ? 'Provjerite unesene podatke.' : body?.title)
      || defaultMessage(response.status);
    throw new ApiError(message, response.status, body?.errors ?? null);
  }
  return response;
}

function defaultMessage(status) {
  if (status === 401) return 'Prijava je istekla. Prijavite se ponovno.';
  if (status === 404) return 'Traženi podatak ne postoji.';
  if (status === 429) return 'Previše pokušaja. Pričekajte minutu i pokušajte ponovno.';
  return `Greška na poslužitelju (${status}).`;
}

async function getJson(path, options) {
  const response = await request(path, options);
  return response.status === 204 ? null : response.json();
}

function sendJson(path, method, body) {
  return getJson(path, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
}

function queryString(params) {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') p.append(k, v);
  }
  const s = p.toString();
  return s ? `?${s}` : '';
}

function fileNameFromHeader(cd, fallback) {
  const utf = /filename\*=UTF-8''([^;]+)/i.exec(cd);
  if (utf) return decodeURIComponent(utf[1]);
  const plain = /filename="?([^";]+)"?/i.exec(cd);
  return plain ? plain[1] : fallback;
}

const api = {
  me: () => getJson('/api/auth/me'),
  login: (oib, password) => sendJson('/api/auth/login', 'POST', { oib, password }),
  register: (companyName, oib, password) => sendJson('/api/auth/register', 'POST', { companyName, oib, password }),
  logout: () => getJson('/api/auth/logout', { method: 'POST' }),

  dashboard: () => getJson('/api/dashboard'),

  categories: () => getJson('/api/categories'),

  obligations: (filter = {}) => getJson('/api/obligations' + queryString(filter)),
  obligation: (id) => getJson(`/api/obligations/${id}`),
  suggestions: (id) => getJson(`/api/obligations/${id}/suggestions`),

  evidenceTypes: () => getJson('/api/evidence-types'),

  evidence: (filter = {}) => getJson('/api/evidence' + queryString(filter)),
  addEvidence: (formData) => getJson('/api/evidence', { method: 'POST', body: formData }),
  deleteEvidence: (id) => getJson(`/api/evidence/${id}`, { method: 'DELETE' }),

  aiStatus: () => getJson('/api/ai/status'),
  analyzeEvidence: (id) => getJson(`/api/evidence/${id}/analysis`, { method: 'POST' }),

  fileUrl: (evidence, inline = false) =>
    evidence.fileUrl ? window.API_BASE + evidence.fileUrl + (inline ? '?inline=true' : '') : null,

  async exportZip(obligationIds) {
    const response = await request('/api/export', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ obligationIds }),
    });
    const name = fileNameFromHeader(response.headers.get('Content-Disposition') || '', 'revizija.zip');
    return { blob: await response.blob(), name };
  },
};

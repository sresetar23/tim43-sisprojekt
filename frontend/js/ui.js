const STATUSES = {
  Valid:        { label: 'Valjano',       tone: 'ok' },
  ExpiringSoon: { label: 'Uskoro ističe', tone: 'warn' },
  Expired:      { label: 'Isteklo',       tone: 'bad' },
  Missing:      { label: 'Nedostaje',     tone: 'bad' },
};

function esc(v) {
  return String(v ?? '').replace(/[&<>"']/g, (c) => (
    { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]
  ));
}

function statusBadge(status) {
  const s = STATUSES[status] ?? { label: status, tone: 'neutral' };
  return `<span class="badge ${s.tone}">${esc(s.label)}</span>`;
}

function formatDate(iso) {
  if (!iso) return '–';
  const [y, m, d] = String(iso).slice(0, 10).split('-');
  return `${d}.${m}.${y}.`;
}

function todayIso() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function plural(n, one, few, many) {
  const m10 = n % 10, m100 = n % 100;
  if (m10 === 1 && m100 !== 11) return one;
  if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return few;
  return many;
}
const obligationCount = (n) => `${n} ${plural(n, 'obveza', 'obveze', 'obveza')}`;
const evidenceCount = (n) => `${n} ${plural(n, 'dokaz', 'dokaza', 'dokaza')}`;

function fileSize(b) {
  if (b == null) return '';
  if (b < 1024) return `${b} B`;
  if (b < 1024 * 1024) return `${(b / 1024).toFixed(0)} KB`;
  return `${(b / 1024 / 1024).toFixed(1)} MB`;
}

function pageHeader(title, subtitle = '', eyebrow = '') {
  return `
    <header class="page-head">
      ${eyebrow ? `<div class="eyebrow">${eyebrow}</div>` : ''}
      <h1>${title}</h1>
      ${subtitle ? `<div class="sub">${subtitle}</div>` : ''}
    </header>`;
}

function loading(text = 'Učitavanje…') {
  return `<div class="loading"><span class="spinner"></span>${esc(text)}</div>`;
}

function errorView(error) {
  return `
    <div class="card">
      <div class="alert">${esc(error?.message || 'Dogodila se greška.')}</div>
      <button class="btn secondary" type="button" onclick="router()">Pokušaj ponovno</button>
    </div>`;
}

let toastTimer;
function toast(message, kind = 'ok') {
  const t = document.getElementById('toast');
  t.textContent = message;
  t.className = 'toast' + (kind === 'error' ? ' error' : '');
  t.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { t.hidden = true; }, 3500);
}

function statusOptions(selected = '') {
  const options = [
    ['', 'Svi statusi'],
    ...Object.entries(STATUSES).map(([k, v]) => [k, v.label]),
    ['Problem', 'Isteklo ili nedostaje'],
  ];
  return options
    .map(([v, n]) => `<option value="${v}" ${v === selected ? 'selected' : ''}>${n}</option>`)
    .join('');
}

function matchesStatus(status, filter) {
  if (!filter) return true;
  if (filter === 'Problem') return status === 'Expired' || status === 'Missing';
  return status === filter;
}

function replaceQuery(params) {
  const [path] = (location.hash || '#/').split('?');
  const s = new URLSearchParams(Object.entries(params).filter(([, v]) => v)).toString();
  history.replaceState(null, '', path + (s ? `?${s}` : ''));
}

function downloadBlob(blob, name) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = name;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function isValidOib(oib) {
  if (!/^\d{11}$/.test(oib)) return false;
  let a = 10;
  for (let i = 0; i < 10; i++) {
    a = (a + Number(oib[i])) % 10;
    if (a === 0) a = 10;
    a = (a * 2) % 11;
  }
  const check = (11 - a) % 10;
  return check === Number(oib[10]);
}

function normalizeOib(value) {
  return value.replace(/\s+/g, '').replace(/^HR/i, '');
}

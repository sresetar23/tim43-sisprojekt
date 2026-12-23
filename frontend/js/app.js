const ROUTES = [
  { pattern: /^\/?$/,                  page: dashboardPage,  nav: 'dashboard', title: 'Nadzorna ploča' },
  { pattern: /^\/catalog$/,            page: catalogPage,    nav: 'catalog',   title: 'Katalog zahtjeva' },
  { pattern: /^\/obligations\/(\d+)$/, page: obligationPage, nav: 'catalog',   title: 'Obveza' },
  { pattern: /^\/evidence$/,           page: evidencePage,   nav: 'evidence',  title: 'Dokazi' },
  { pattern: /^\/export$/,             page: exportPage,     nav: 'export',    title: 'Izvoz za reviziju' },
  { pattern: /^\/login$/,              page: loginPage,      public: true,     title: 'Prijava' },
  { pattern: /^\/register$/,           page: registerPage,   public: true,     title: 'Registracija' },
];

window.session = { company: null, ai: { enabled: false, model: null } };

async function startSession(company) {
  session.company = company;
  try { session.ai = await api.aiStatus(); } catch { session.ai = { enabled: false, model: null }; }
  renderAccount();
}

function endSession() {
  session.company = null;
  session.ai = { enabled: false, model: null };
}

function renderAccount() {
  const el = document.getElementById('account');
  const c = session.company;
  el.innerHTML = c ? `
    <div class="account-name">${esc(c.name)}</div>
    <div class="account-oib">OIB ${esc(c.oib)}</div>
    <button class="btn sm" type="button" id="logout">Odjava</button>` : '';
  el.querySelector('#logout')?.addEventListener('click', logout);
}

async function logout() {
  try { await api.logout(); } catch { }
  endSession();
  toast('Odjavljeni ste.');
  location.hash = '#/login';
}

window.onUnauthorized = () => {
  if (!session.company) return;
  endSession();
  toast('Prijava je istekla. Prijavite se ponovno.', 'error');
  const current = location.hash.replace(/^#/, '') || '/';
  location.hash = `#/login?next=${encodeURIComponent(current)}`;
};

let renderCount = 0;

async function router() {
  const hash = location.hash.replace(/^#/, '') || '/';
  const [path, query = ''] = hash.split('?');
  const route = ROUTES.find((r) => r.pattern.test(path));

  const authEl = document.getElementById('auth');
  const appEl = document.getElementById('app');

  if (route && !route.public && !session.company) {
    location.replace(`#/login?next=${encodeURIComponent(hash)}`);
    return;
  }
  if (route?.public && session.company) {
    location.replace('#/');
    return;
  }

  authEl.hidden = !route?.public;
  appEl.hidden = !!route?.public;
  const main = route?.public ? authEl : document.getElementById('main');
  const count = ++renderCount;

  document.querySelectorAll('.nav a').forEach((a) => {
    a.classList.toggle('active', a.dataset.nav === route?.nav);
  });

  if (!route) {
    main.innerHTML = pageHeader('Stranica ne postoji') + '<p><a href="#/">Natrag na nadzornu ploču</a></p>';
    return;
  }

  document.title = `${route.title} · Evidence Portal`;
  window.scrollTo(0, 0);

  const ctx = {
    main,
    params: path.match(route.pattern).slice(1),
    query: new URLSearchParams(query),
    queryString: query ? `?${query}` : '',
    isActive: () => count === renderCount,
  };

  try {
    await route.page(ctx);
  } catch (err) {
    console.error(err);
    if (ctx.isActive() && err.status !== 401) main.innerHTML = errorView(err);
  }
}

window.addEventListener('hashchange', router);
document.addEventListener('DOMContentLoaded', async () => {
  try {
    await startSession(await api.me());
  } catch (err) {
    if (err.status !== 401) {
      const authEl = document.getElementById('auth');
      authEl.hidden = false;
      authEl.innerHTML = `<div style="max-width:520px;width:100%">${errorView(err)}</div>`;
      authEl.querySelector('button').onclick = () => location.reload();
      return;
    }
  }
  router();
});

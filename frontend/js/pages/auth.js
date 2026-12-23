function authCard(title, body, switchLink) {
  const fileWarning = location.protocol === 'file:'
    ? `<div class="alert info small" style="margin-top:16px">
         Prijava ne radi kad je stranica otvorena izravno kao datoteka.
         Pokrenite backend i otvorite <a href="http://localhost:5027">http://localhost:5027</a>.
       </div>`
    : '';
  return `
    <section class="card auth-card">
      <div class="auth-brand">Evidence Portal</div>
      <div class="muted small">Dokazi usklađenosti sa Zakonom o kibernetičkoj sigurnosti</div>
      ${fileWarning}
      <h1>${title}</h1>
      ${body}
      <p class="auth-switch muted small">${switchLink}</p>
    </section>`;
}

function nextPage(ctx) {
  const next = ctx.query.get('next') || '';
  return next.startsWith('/') && !next.startsWith('/login') && !next.startsWith('/register') ? `#${next}` : '#/';
}

async function loginPage(ctx) {
  ctx.main.innerHTML = authCard('Prijava', `
    <form novalidate>
      <div class="alert" data-form-error hidden style="margin-top:16px"></div>
      <div data-field="oib">
        <label class="lbl" for="l-oib">OIB tvrtke</label>
        <input type="text" id="l-oib" inputmode="numeric" maxlength="16" autocomplete="username" placeholder="11 znamenki">
        <div class="field-error" data-error="oib"></div>
      </div>
      <div data-field="password">
        <label class="lbl" for="l-password">Lozinka</label>
        <input type="password" id="l-password" autocomplete="current-password">
        <div class="field-error" data-error="password"></div>
      </div>
      <button class="btn" type="submit">Prijavi se</button>
    </form>`,
    `Tvrtka još nema račun? <a href="#/register${ctx.queryString}">Registrirajte se</a>`);

  const form = ctx.main.querySelector('form');
  const errors = formErrors(form);
  const oibInput = form.querySelector('#l-oib');
  const passwordInput = form.querySelector('#l-password');
  oibInput.focus();

  oibInput.addEventListener('input', () => errors.clear('oib'));
  passwordInput.addEventListener('input', () => errors.clear('password'));

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    errors.clearAll();

    const oib = normalizeOib(oibInput.value);
    const password = passwordInput.value;
    const g = {};
    if (!oib) g.oib = ['OIB je obavezan.'];
    else if (!/^\d{11}$/.test(oib)) g.oib = ['OIB mora imati 11 znamenki.'];
    if (!password) g.password = ['Lozinka je obavezna.'];
    if (Object.keys(g).length) { errors.show(g); return; }

    const button = form.querySelector('button[type=submit]');
    button.disabled = true;
    button.textContent = 'Prijava…';
    try {
      const company = await api.login(oib, password);
      await startSession(company);
      location.hash = nextPage(ctx);
    } catch (err) {
      errors.show(err.errors, err.errors ? '' : err.message);
      passwordInput.value = '';
      passwordInput.focus();
    } finally {
      button.disabled = false;
      button.textContent = 'Prijavi se';
    }
  });
}

async function registerPage(ctx) {
  ctx.main.innerHTML = authCard('Registracija tvrtke', `
    <form novalidate>
      <div class="alert" data-form-error hidden style="margin-top:16px"></div>
      <div data-field="companyName">
        <label class="lbl" for="r-name">Naziv tvrtke</label>
        <input type="text" id="r-name" maxlength="200" autocomplete="organization" placeholder="npr. Primjer d.o.o.">
        <div class="field-error" data-error="companyName"></div>
      </div>
      <div data-field="oib">
        <label class="lbl" for="r-oib">OIB tvrtke</label>
        <input type="text" id="r-oib" inputmode="numeric" maxlength="16" autocomplete="username" placeholder="11 znamenki">
        <div class="field-error" data-error="oib"></div>
      </div>
      <div data-field="password">
        <label class="lbl" for="r-password">Lozinka</label>
        <input type="password" id="r-password" autocomplete="new-password" maxlength="128">
        <div class="hint">Najmanje 8 znakova.</div>
        <div class="field-error" data-error="password"></div>
      </div>
      <div data-field="confirm">
        <label class="lbl" for="r-confirm">Ponovite lozinku</label>
        <input type="password" id="r-confirm" autocomplete="new-password" maxlength="128">
        <div class="field-error" data-error="confirm"></div>
      </div>
      <button class="btn" type="submit">Registriraj tvrtku</button>
    </form>`,
    `Tvrtka već ima račun? <a href="#/login${ctx.queryString}">Prijavite se</a>`);

  const form = ctx.main.querySelector('form');
  const errors = formErrors(form);
  const $ = (sel) => form.querySelector(sel);
  $('#r-name').focus();

  [['#r-name', 'companyName'], ['#r-oib', 'oib'], ['#r-password', 'password'], ['#r-confirm', 'confirm']]
    .forEach(([sel, field]) => $(sel).addEventListener('input', () => errors.clear(field)));

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    errors.clearAll();

    const companyName = $('#r-name').value.trim();
    const oib = normalizeOib($('#r-oib').value);
    const password = $('#r-password').value;
    const confirm = $('#r-confirm').value;

    const g = {};
    if (!companyName) g.companyName = ['Naziv tvrtke je obavezan.'];
    if (!oib) g.oib = ['OIB je obavezan.'];
    else if (!isValidOib(oib)) g.oib = ['OIB mora imati 11 znamenki i ispravnu kontrolnu znamenku.'];
    if (password.length < 8) g.password = ['Lozinka mora imati barem 8 znakova.'];
    if (password !== confirm) g.confirm = ['Lozinke se ne podudaraju.'];
    if (Object.keys(g).length) { errors.show(g); return; }

    const button = form.querySelector('button[type=submit]');
    button.disabled = true;
    button.textContent = 'Registracija…';
    try {
      const company = await api.register(companyName, oib, password);
      await startSession(company);
      toast(`Tvrtka ${company.name} je registrirana.`);
      location.hash = nextPage(ctx);
    } catch (err) {
      errors.show(err.errors, err.errors ? '' : err.message);
    } finally {
      button.disabled = false;
      button.textContent = 'Registriraj tvrtku';
    }
  });
}

function formErrors(form) {
  const general = form.querySelector('[data-form-error]');

  function clear(field) {
    const el = form.querySelector(`[data-error="${field}"]`);
    if (el) el.textContent = '';
    form.querySelector(`[data-field="${field}"]`)?.classList.remove('has-error');
  }

  function clearAll() {
    form.querySelectorAll('[data-error]').forEach((el) => { el.textContent = ''; });
    form.querySelectorAll('.has-error').forEach((el) => el.classList.remove('has-error'));
    general.hidden = true;
    general.textContent = '';
  }

  function show(errors, message) {
    const unshown = [];
    for (const [key, messages] of Object.entries(errors || {})) {
      const field = key.charAt(0).toLowerCase() + key.slice(1);
      const el = form.querySelector(`[data-error="${field}"]`);
      if (el) {
        el.textContent = messages.join(' ');
        form.querySelector(`[data-field="${field}"]`)?.classList.add('has-error');
      } else {
        unshown.push(...messages);
      }
    }
    if (message || unshown.length) {
      general.textContent = [message, ...unshown].filter(Boolean).join(' ');
      general.hidden = false;
    }
  }

  return { clear, clearAll, show };
}

function evidenceTable(items, { showObligation = false } = {}) {
  if (!items.length) {
    return `<div class="table-wrap"><div class="empty">Još nema priloženih dokaza.</div></div>`;
  }

  const rows = items.map((d) => {
    let name = esc(d.name);
    if (d.fileUrl) {
      name = `<a class="name-link" href="${esc(api.fileUrl(d, true))}" target="_blank" rel="noopener">${name}</a>`;
    } else if (d.url) {
      name = `<a class="name-link" href="${esc(d.url)}" target="_blank" rel="noopener noreferrer">${name}</a>`;
    }

    const extra = [];
    if (d.text) {
      const mono = d.evidenceTypeCode === 'CONFIGURATION' ? ' mono' : '';
      extra.push(`<div class="snippet${mono}" title="${esc(d.text)}">${esc(d.text)}</div>`);
    }
    if (d.description) extra.push(`<div class="snippet">${esc(d.description)}</div>`);
    if (d.fileName && d.fileName !== d.name) {
      extra.push(`<div class="snippet">${esc(d.fileName)} · ${fileSize(d.fileSize)}</div>`);
    }
    if (!showObligation) extra.push(`<div class="snippet">Odgovorna osoba: ${esc(d.responsiblePerson)}</div>`);

    return `
      <tr>
        ${showObligation ? `<td class="rowhead nowrap"><a class="name-link" href="#/obligations/${d.obligationId}" title="${esc(d.obligationName)}">${esc(d.obligationCode)}</a></td>` : ''}
        <td class="${showObligation ? '' : 'rowhead'}">${name}${extra.join('')}</td>
        <td>${esc(d.evidenceType)}</td>
        ${showObligation
          ? `<td class="nowrap">${formatDate(d.date)}</td>
             <td class="nowrap">${formatDate(d.validUntil)}</td>
             <td>${esc(d.responsiblePerson)}</td>`
          : `<td class="nowrap">${formatDate(d.date)}<div class="snippet">vrijedi do ${formatDate(d.validUntil)}</div></td>`}
        <td>${statusBadge(d.status)}${aiChip(d)}</td>
        <td class="actions">
          ${d.fileUrl ? `<a class="btn sm secondary" href="${esc(api.fileUrl(d))}">Preuzmi</a>` : ''}
          <button class="btn sm danger" type="button" data-delete="${d.id}" data-name="${esc(d.name)}">Obriši</button>
        </td>
      </tr>
      ${d.aiAnalysis ? `
      <tr class="ai-row" data-ai-for="${d.id}" hidden>
        <td colspan="${showObligation ? 9 : 6}">${aiAssessment(d.aiAnalysis, { rerunButton: true })}</td>
      </tr>` : ''}`;
  }).join('');

  return `
    <div class="table-wrap">
      <table>
        <thead>
          <tr>
            ${showObligation ? '<th>Obveza</th>' : ''}
            <th style="min-width:180px">Naziv</th><th>Vrsta</th><th>Datum</th>
            ${showObligation ? '<th>Vrijedi do</th><th>Odgovorna osoba</th>' : ''}<th>Status</th><th></th>
          </tr>
        </thead>
        <tbody>${rows}</tbody>
      </table>
    </div>`;
}

function enableEvidenceActions(container, refresh) {
  container.addEventListener('click', async (e) => {
    const del = e.target.closest('[data-delete]');
    const details = e.target.closest('[data-ai-details]');
    const run = e.target.closest('[data-ai-run]');

    if (details) {
      const row = container.querySelector(`tr[data-ai-for="${details.dataset.aiDetails}"]`);
      if (row) row.hidden = !row.hidden;
      return;
    }

    if (run) {
      const id = run.dataset.aiRun;
      const originalText = run.textContent;
      run.disabled = true;
      run.textContent = 'AI analizira…';
      try {
        const a = await api.analyzeEvidence(id);
        toast(a.status === 'Error' ? 'AI provjera nije uspjela.' : 'AI provjera je završena.',
          a.status === 'Error' ? 'error' : 'ok');
        await refresh();
        const row = container.querySelector(`tr[data-ai-for="${id}"]`);
        if (row) row.hidden = false;
      } catch (err) {
        run.disabled = false;
        run.textContent = originalText;
        toast(err.message, 'error');
      }
      return;
    }

    if (del) {
      if (!confirm(`Obrisati dokaz „${del.dataset.name}”?`)) return;
      del.disabled = true;
      try {
        await api.deleteEvidence(del.dataset.delete);
        toast('Dokaz je obrisan.');
        await refresh();
      } catch (err) {
        del.disabled = false;
        toast(err.message, 'error');
      }
    }
  });
}

const COVERAGE = {
  Full:    { label: 'Pokriva',    tone: 'ok' },
  Partial: { label: 'Djelomično', tone: 'warn' },
  None:    { label: 'Ne pokriva', tone: 'bad' },
};

function coverageBadge(c) {
  const x = COVERAGE[c];
  return x ? `<span class="badge ${x.tone}">${x.label}</span>` : '';
}

function aiSummary(a) {
  if (a.status === 'Error') {
    return { tone: 'neutral', short: 'AI: greška', text: `AI provjera nije uspjela. ${a.error ?? ''}` };
  }
  const selected = a.selectedObligationCode;
  const suggested = a.suggestedObligationCode;

  switch (a.verdict) {
    case 'Confirmed':
      return { tone: 'ok', short: 'AI: pokriva',
        text: `AI potvrđuje: dokaz spada pod ${selected} i pokriva tu obvezu.` };
    case 'Partial':
      return { tone: 'warn', short: 'AI: djelomično',
        text: a.matches || !suggested
          ? `AI: dokaz spada pod ${selected}, ali je pokriva samo djelomično.`
          : `AI: dokaz je djelomično relevantan za ${selected}, ali najbolje odgovara obvezi ${suggested}.` };
    case 'Mismatch':
      return a.matches
        ? { tone: 'bad', short: 'AI: ne pokriva',
            text: `AI: dokaz se odnosi na ${selected}, ali ne dokazuje da je obveza ispunjena.` }
        : { tone: 'bad', short: `AI: → ${suggested}`,
            text: `AI misli da dokaz spada pod ${suggested}, a ne pod odabranu obvezu ${selected}.` };
    default:
      return { tone: 'bad', short: 'AI: bez obveze',
        text: 'AI nije pronašao nijednu obvezu kojoj bi ovaj dokaz odgovarao.' };
  }
}

function aiChip(d) {
  if (!d.aiAnalysis) {
    return window.session?.ai.enabled
      ? `<button type="button" class="ai-chip" data-ai-run="${d.id}">AI provjera</button>`
      : '';
  }
  const s = aiSummary(d.aiAnalysis);
  return `<button type="button" class="ai-chip ${s.tone}" data-ai-details="${d.id}"
            title="${esc(s.text)}">${esc(s.short)}</button>`;
}

function aiAssessment(a, { rerunButton = false } = {}) {
  const s = aiSummary(a);
  const time = new Date(a.createdUtc).toLocaleString('hr-HR', { dateStyle: 'short', timeStyle: 'short' });
  const link = (id, code, name) => `<a href="#/obligations/${id}">${esc(code)}</a> · ${esc(name)}`;

  let details = '';
  if (a.status === 'Success') {
    const rows = [];
    if (a.matches) {
      rows.push(`
        <dt>Obveza</dt>
        <dd>${link(a.selectedObligationId, a.selectedObligationCode, a.selectedObligationName)} ${coverageBadge(a.selectedCoverage)}
          <div class="muted small">AI je odabrao istu obvezu kao korisnik${a.confidence != null ? ` (pouzdanost ${a.confidence}%)` : ''}.</div>
          ${a.reasoning ? `<div class="ai-reasoning">${esc(a.reasoning)}</div>` : ''}</dd>`);
    } else {
      rows.push(`
        <dt>Odabrana obveza</dt>
        <dd>${link(a.selectedObligationId, a.selectedObligationCode, a.selectedObligationName)} ${coverageBadge(a.selectedCoverage)}
          ${a.selectedReasoning ? `<div class="ai-reasoning">${esc(a.selectedReasoning)}</div>` : ''}</dd>`);
      rows.push(`
        <dt>AI predlaže</dt>
        <dd>${a.suggestedObligationId
            ? `${link(a.suggestedObligationId, a.suggestedObligationCode, a.suggestedObligationName)} ${coverageBadge(a.suggestedCoverage)}`
            : 'Nijednu obvezu s popisa'}
          ${a.confidence != null ? `<div class="muted small">Pouzdanost ${a.confidence}%</div>` : ''}
          ${a.reasoning ? `<div class="ai-reasoning">${esc(a.reasoning)}</div>` : ''}</dd>`);
    }

    const others = a.relevant.filter((r) => r.obligationId !== a.selectedObligationId && r.obligationId !== a.suggestedObligationId);
    if (others.length) {
      rows.push(`
        <dt>Također relevantno</dt>
        <dd><ul class="ai-list">${others.map((r) => `
          <li>${link(r.obligationId, r.code, r.name)} ${coverageBadge(r.coverage)}
            <div class="muted small">${esc(r.reasoning)}</div></li>`).join('')}</ul></dd>`);
    }

    details = `<dl class="ai-dl">${rows.join('')}</dl>`
      + (a.contentNote ? `<div class="alert info small">${esc(a.contentNote)}</div>` : '');
  }

  return `
    <div class="ai-box ${s.tone}">
      <div class="ai-title">Procjena AI-ja <span class="muted small">· ${esc(a.model ?? '')} · ${esc(time)}</span></div>
      <p class="ai-verdict">${esc(s.text)}</p>
      ${details}
      <div class="muted small">AI procjena je savjetodavna i ne utječe na status i pokrivenost na nadzornoj ploči.</div>
      ${rerunButton && window.session?.ai.enabled
        ? `<button type="button" class="btn sm secondary" style="margin-top:10px" data-ai-run="${a.evidenceId}">Ponovi AI provjeru</button>`
        : ''}
    </div>`;
}

const LAST_PERSON_KEY = 'evidence-portal.responsiblePerson';

function evidenceForm(container, o) {
  const types = o.types;
  let type = types[0];
  let file = null;

  const obligationPicker = o.obligations
    ? `
      <label class="lbl" for="f-obligation">Obveza</label>
      <div data-field="obligationId">
        <select id="f-obligation">
          <option value="">— odaberi obvezu —</option>
          ${groupedObligationOptions(o.obligations, o.obligationId)}
        </select>
        <div class="field-error" data-error="obligationId"></div>
      </div>`
    : '';

  const typePicker = o.typePicker === 'dropdown'
    ? `
      <label class="lbl" for="f-type">Vrsta dokaza</label>
      <div data-field="evidenceTypeId">
        <select id="f-type">
          ${types.map((t) => `<option value="${t.id}">${esc(t.name)}</option>`).join('')}
        </select>
        <div class="field-error" data-error="evidenceTypeId"></div>
      </div>`
    : `
      <div class="chips" role="radiogroup" aria-label="Vrsta dokaza">
        ${types.map((t, i) => `
          <button type="button" class="chip ${i === 0 ? 'active' : ''}" role="radio"
                  aria-checked="${i === 0}" data-type="${t.id}">${esc(t.name)}</button>`).join('')}
      </div>
      <div class="field-error" data-error="evidenceTypeId"></div>`;

  container.innerHTML = `
    <form class="evidence-form" novalidate>
      <div class="alert" data-form-error hidden></div>
      ${obligationPicker}
      ${typePicker}
      <div data-content></div>

      <div class="row-2">
        <div data-field="responsiblePerson">
          <label class="lbl" for="f-person">Odgovorna osoba</label>
          <input type="text" id="f-person" maxlength="200" placeholder="Ime i prezime" autocomplete="name">
          <div class="field-error" data-error="responsiblePerson"></div>
        </div>
        <div data-field="date">
          <label class="lbl" for="f-date">Datum dokaza</label>
          <input type="date" id="f-date">
          <div class="field-error" data-error="date"></div>
        </div>
      </div>

      <label class="lbl" for="f-name">Naziv <span class="optional">(neobavezno)</span></label>
      <input type="text" id="f-name" maxlength="300"
             placeholder="Ako ostane prazno, koristi se naziv datoteke ili poveznice">

      <label class="lbl" for="f-description">Napomena <span class="optional">(neobavezno)</span></label>
      <textarea id="f-description" rows="2" maxlength="2000"></textarea>

      <div class="form-actions">
        <button class="btn" type="submit">Spremi dokaz</button>
        ${window.session?.ai.enabled
          ? `<span class="muted small" style="margin-left:12px">Nakon spremanja AI (${esc(window.session.ai.model)}) provjerava pod koju obvezu dokaz spada.</span>`
          : ''}
      </div>
      <div data-ai-result hidden></div>
    </form>`;

  const form = container.querySelector('form');
  const $ = (sel) => form.querySelector(sel);
  const content = $('[data-content]');
  const dateInput = $('#f-date');
  const errors = formErrors(form);

  dateInput.value = todayIso();
  dateInput.max = todayIso();
  $('#f-person').value = localStorage.getItem(LAST_PERSON_KEY) || '';

  if (o.typePicker === 'dropdown') {
    $('#f-type').addEventListener('change', (e) => selectType(Number(e.target.value)));
  } else {
    form.querySelectorAll('.chip').forEach((chip) => {
      chip.addEventListener('click', () => selectType(Number(chip.dataset.type)));
    });
  }

  if (o.obligations) {
    $('#f-obligation').addEventListener('change', (e) => {
      errors.clear('obligationId');
      o.onObligationChange?.(e.target.value ? Number(e.target.value) : null);
    });
  }

  function selectType(id) {
    type = types.find((t) => t.id === id) ?? types[0];
    form.querySelectorAll('.chip').forEach((c) => {
      const active = Number(c.dataset.type) === type.id;
      c.classList.toggle('active', active);
      c.setAttribute('aria-checked', active);
    });
    file = null;
    renderContent();
  }

  function renderContent() {
    const mode = type.inputMode;
    const parts = [];

    if (mode === 'File' || mode === 'FileOrText') {
      const ext = type.allowedExtensions;
      parts.push(`
        <div data-field="file">
          <label class="lbl" for="f-file">Datoteka</label>
          <label class="dropzone" tabindex="0">
            <input type="file" id="f-file" hidden ${ext.length ? `accept="${esc(ext.join(','))}"` : ''}>
            <span data-dz-text>Povuci datoteku ovdje ili odaberi</span>
          </label>
          <div class="dz-row" data-dz-actions hidden>
            <button type="button" class="btn sm secondary" data-remove>Ukloni datoteku</button>
          </div>
          ${ext.length ? `<div class="hint">Dozvoljeno: ${esc(ext.join(', '))}</div>` : ''}
          <div class="field-error" data-error="file"></div>
        </div>`);
    }

    if (mode === 'FileOrText') {
      parts.push(`
        <div data-field="text">
          <label class="lbl" for="f-text">ili zalijepi isječak konfiguracije</label>
          <textarea id="f-text" class="mono" rows="6" placeholder="npr. pravila vatrozida, postavke zadržavanja logova…"></textarea>
          <div class="field-error" data-error="text"></div>
        </div>`);
    }

    if (mode === 'Text') {
      parts.push(`
        <div data-field="text">
          <label class="lbl" for="f-text">Bilješka</label>
          <textarea id="f-text" rows="5"
            placeholder="Opis provedbe mjere: što je napravljeno, tko je odgovoran, kada je zadnje pregledano…"></textarea>
          <div class="field-error" data-error="text"></div>
        </div>`);
    }

    if (mode === 'Url') {
      parts.push(`
        <div data-field="url">
          <label class="lbl" for="f-url">Poveznica</label>
          <input type="url" id="f-url" maxlength="2000" placeholder="https://">
          <div class="field-error" data-error="url"></div>
        </div>`);
    }

    content.innerHTML = parts.join('');
    wireDropzone();
  }

  function wireDropzone() {
    const zone = content.querySelector('.dropzone');
    if (!zone) return;
    const input = zone.querySelector('input[type=file]');
    const text = zone.querySelector('[data-dz-text]');
    const actions = content.querySelector('[data-dz-actions]');

    const setFile = (f) => {
      file = f || null;
      zone.classList.toggle('has-file', !!file);
      text.textContent = file
        ? `${file.name} (${fileSize(file.size)})`
        : 'Povuci datoteku ovdje ili odaberi';
      actions.hidden = !file;
      if (!file) input.value = '';
      errors.clear('file');
    };

    input.addEventListener('change', () => setFile(input.files[0]));
    zone.addEventListener('keydown', (e) => {
      if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); input.click(); }
    });
    zone.addEventListener('dragover', (e) => { e.preventDefault(); zone.classList.add('drag'); });
    zone.addEventListener('dragleave', () => zone.classList.remove('drag'));
    zone.addEventListener('drop', (e) => {
      e.preventDefault();
      zone.classList.remove('drag');
      if (e.dataTransfer.files.length) setFile(e.dataTransfer.files[0]);
    });
    actions.querySelector('[data-remove]').addEventListener('click', () => setFile(null));
  }

  $('#f-person').addEventListener('input', () => errors.clear('responsiblePerson'));
  $('#f-date').addEventListener('input', () => errors.clear('date'));
  content.addEventListener('input', (e) => {
    if (e.target.id === 'f-text') { errors.clear('text'); errors.clear('file'); }
    if (e.target.id === 'f-url') errors.clear('url');
  });

  function validate(p) {
    const g = {};
    if (!p.obligationId) g.obligationId = ['Odaberite obvezu.'];
    if (!p.responsiblePerson) g.responsiblePerson = ['Odgovorna osoba je obavezna.'];
    if (p.date && p.date > todayIso()) g.date = ['Datum dokaza ne može biti u budućnosti.'];

    const mode = type.inputMode;
    if (mode === 'File' && !file) g.file = [`Za vrstu "${type.name}" potrebno je priložiti datoteku.`];
    if (mode === 'Text' && !p.text) g.text = [`Za vrstu "${type.name}" potrebno je unijeti tekst.`];
    if (mode === 'FileOrText' && !file && !p.text) g.file = ['Priložite datoteku ili unesite tekst.'];
    if (mode === 'Url') {
      if (!p.url) g.url = ['Potrebno je unijeti poveznicu.'];
      else if (!/^https?:\/\/\S+$/i.test(p.url)) g.url = ['Poveznica mora biti ispravan http(s) URL.'];
    }
    return g;
  }

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    errors.clearAll();

    const p = {
      obligationId: o.obligations ? $('#f-obligation').value : o.obligationId,
      responsiblePerson: $('#f-person').value.trim(),
      date: dateInput.value,
      name: $('#f-name').value.trim(),
      description: $('#f-description').value.trim(),
      text: content.querySelector('#f-text')?.value.trim() || '',
      url: content.querySelector('#f-url')?.value.trim() || '',
    };

    const clientErrors = validate(p);
    if (Object.keys(clientErrors).length) {
      errors.show(clientErrors);
      return;
    }

    const fd = new FormData();
    fd.append('obligationId', p.obligationId);
    fd.append('evidenceTypeId', type.id);
    fd.append('responsiblePerson', p.responsiblePerson);
    if (p.date) fd.append('date', p.date);
    if (p.name) fd.append('name', p.name);
    if (p.description) fd.append('description', p.description);
    if (p.text) fd.append('text', p.text);
    if (p.url) fd.append('url', p.url);
    if (file) fd.append('file', file, file.name);

    const button = form.querySelector('button[type=submit]');
    button.disabled = true;
    button.textContent = 'Spremanje…';

    let evidence;
    try {
      evidence = await api.addEvidence(fd);
    } catch (err) {
      errors.show(err.errors, err.errors ? '' : err.message);
      return;
    } finally {
      button.disabled = false;
      button.textContent = 'Spremi dokaz';
    }

    localStorage.setItem(LAST_PERSON_KEY, p.responsiblePerson);
    toast(`Dokaz „${evidence.name}” je spremljen uz ${evidence.obligationCode}.`);

    $('#f-name').value = '';
    $('#f-description').value = '';
    dateInput.value = todayIso();
    file = null;
    renderContent();

    try { await o.onSaved?.(evidence); } catch (err) { toast(err.message, 'error'); }

    await runAiCheck(evidence);
  });

  const aiEl = $('[data-ai-result]');
  let aiRun = 0;

  async function runAiCheck(evidence) {
    if (!window.session?.ai.enabled) return;
    const run = ++aiRun;

    aiEl.hidden = false;
    aiEl.innerHTML = `
      <div class="ai-box neutral">
        <div class="ai-title">Procjena AI-ja</div>
        <div class="loading" style="padding:6px 0 0">
          <span class="spinner"></span>
          AI provjerava pod koju obvezu spada „${esc(evidence.name)}” i pokriva li ${esc(evidence.obligationCode)}…
        </div>
      </div>`;

    try {
      const a = await api.analyzeEvidence(evidence.id);
      if (run !== aiRun) return;
      aiEl.innerHTML = `<div class="small muted" style="margin-top:16px">Dokaz: ${esc(evidence.name)}</div>` + aiAssessment(a);
      await o.onSaved?.(evidence);
    } catch (err) {
      if (run !== aiRun) return;
      aiEl.innerHTML = `
        <div class="ai-box neutral">
          <div class="ai-title">Procjena AI-ja</div>
          <p class="ai-verdict">AI provjera nije uspjela: ${esc(err.message)}</p>
          <div class="muted small">Dokaz je spremljen. Provjeru možete ponoviti iz tablice dokaza.</div>
        </div>`;
    }
  }

  renderContent();
}

function groupedObligationOptions(obligations, selectedId) {
  const groups = new Map();
  for (const ob of obligations) {
    if (!groups.has(ob.category)) groups.set(ob.category, []);
    groups.get(ob.category).push(ob);
  }
  return [...groups].map(([category, list]) => `
    <optgroup label="${esc(category)}">
      ${list.map((ob) => `
        <option value="${ob.id}" ${ob.id === selectedId ? 'selected' : ''}>${esc(ob.code)} · ${esc(ob.name)}</option>`).join('')}
    </optgroup>`).join('');
}

function suggestionsCard(suggestions, emptyText = 'Odaberite obvezu za prikaz prijedloga.') {
  const body = suggestions?.length
    ? `<p class="muted" style="margin-top:0">Što se obično smatra prihvatljivim:</p>
       <ul class="list">${suggestions.map((p) => `<li>${esc(capitalize(p))}</li>`).join('')}</ul>`
    : `<p class="muted" style="margin:0">${esc(emptyText)}</p>`;
  return `<section class="card"><h2>Prijedlozi dokaza</h2>${body}</section>`;
}

const capitalize = (s) => (s ? s.charAt(0).toUpperCase() + s.slice(1) : s);

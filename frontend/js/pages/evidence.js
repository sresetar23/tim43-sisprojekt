async function evidencePage(ctx) {
  const header = pageHeader('Dokazi', 'Dodaj dokaz uz obvezu i pregledaj sve priložene dokaze');
  ctx.main.innerHTML = header + loading();

  const [obligations, types, evidence] = await Promise.all([api.obligations(), api.evidenceTypes(), api.evidence()]);
  if (!ctx.isActive()) return;

  const initialObligation = Number(ctx.query.get('obligation')) || null;
  let allEvidence = evidence;
  const filter = { obligation: '', type: '', status: '' };

  ctx.main.innerHTML = header + `
    <div class="grid-2">
      <section class="card">
        <h2>Dodaj dokaz</h2>
        <div id="e-form"></div>
      </section>
      <aside class="stack" id="e-suggestions">${suggestionsCard(null)}</aside>
    </div>

    <section class="card" style="margin-top:24px">
      <h2>Svi dokazi</h2>
      <div class="filters">
        <select id="e-f-obligation">
          <option value="">Sve obveze</option>
          ${groupedObligationOptions(obligations)}
        </select>
        <select id="e-f-type">
          <option value="">Sve vrste</option>
          ${types.map((t) => `<option value="${t.id}">${esc(t.name)}</option>`).join('')}
        </select>
        <select id="e-f-status">${statusOptions()}</select>
      </div>
      <div id="e-table"></div>
    </section>`;

  const table = ctx.main.querySelector('#e-table');
  const suggestionsEl = ctx.main.querySelector('#e-suggestions');

  function renderTable() {
    const visible = allEvidence.filter((d) =>
      (!filter.obligation || String(d.obligationId) === filter.obligation)
      && (!filter.type || String(d.evidenceTypeId) === filter.type)
      && matchesStatus(d.status, filter.status));
    table.innerHTML = evidenceTable(visible, { showObligation: true })
      + `<p class="muted small">Prikazano: ${evidenceCount(visible.length)} od ${allEvidence.length}.</p>`;
  }

  async function refreshTable() {
    allEvidence = await api.evidence();
    if (ctx.isActive()) renderTable();
  }

  let lastSuggestionRequest = 0;
  async function showSuggestions(obligationId) {
    const req = ++lastSuggestionRequest;
    if (!obligationId) { suggestionsEl.innerHTML = suggestionsCard(null); return; }
    try {
      const suggestions = await api.suggestions(obligationId);
      if (req === lastSuggestionRequest && ctx.isActive()) {
        suggestionsEl.innerHTML = suggestionsCard(suggestions, 'Za ovu obvezu nema prijedloga.');
      }
    } catch {
      suggestionsEl.innerHTML = suggestionsCard(null, 'Prijedloge nije moguće učitati.');
    }
  }

  [['#e-f-obligation', 'obligation'], ['#e-f-type', 'type'], ['#e-f-status', 'status']].forEach(([sel, key]) => {
    ctx.main.querySelector(sel).addEventListener('change', (e) => { filter[key] = e.target.value; renderTable(); });
  });

  enableEvidenceActions(table, refreshTable);

  evidenceForm(ctx.main.querySelector('#e-form'), {
    types,
    obligations,
    obligationId: initialObligation,
    typePicker: 'dropdown',
    onObligationChange: showSuggestions,
    onSaved: refreshTable,
  });

  if (initialObligation) showSuggestions(initialObligation);
  renderTable();
}

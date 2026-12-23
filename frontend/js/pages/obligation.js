async function obligationPage(ctx) {
  const id = Number(ctx.params[0]);
  ctx.main.innerHTML = loading();

  const [obligation, types] = await Promise.all([api.obligation(id), api.evidenceTypes()]);
  if (!ctx.isActive()) return;
  document.title = `${obligation.code} · Evidence Portal`;

  ctx.main.innerHTML = `
    <div id="o-header"></div>
    <div class="grid-2">
      <div class="stack">
        <section class="card">
          <h2>Priloženi dokazi</h2>
          <div id="o-evidence"></div>
        </section>
        <section class="card">
          <h2>Dodaj dokaz</h2>
          <div id="o-form"></div>
        </section>
      </div>
      <aside class="stack">
        ${suggestionsCard(obligation.evidenceSuggestions, 'Za ovu obvezu nema prijedloga.')}
      </aside>
    </div>`;

  const headerEl = ctx.main.querySelector('#o-header');
  const evidenceEl = ctx.main.querySelector('#o-evidence');

  function render(o) {
    const until = o.validUntil
      ? ` · Pokriveno do ${formatDate(o.validUntil)}`
      : '';
    headerEl.innerHTML = pageHeader(
      `${esc(o.code)} · ${esc(o.name)}`,
      `Izvor: ${esc(o.source)} · Interval pregleda: ${o.reviewIntervalMonths} ${plural(o.reviewIntervalMonths, 'mjesec', 'mjeseca', 'mjeseci')}`,
      `<a href="#/catalog?category=${o.categoryId}" style="color:inherit">${esc(o.category)}</a>`)
      + `<p class="description">${esc(o.description)}</p>
         <p style="margin:10px 0 0">${statusBadge(o.status)} <span class="muted small">${evidenceCount(o.evidence.length)}${until}</span></p>`;
    evidenceEl.innerHTML = evidenceTable(o.evidence);
  }

  async function refresh() {
    const fresh = await api.obligation(id);
    if (ctx.isActive()) render(fresh);
  }

  render(obligation);
  enableEvidenceActions(evidenceEl, refresh);

  evidenceForm(ctx.main.querySelector('#o-form'), {
    types,
    obligationId: id,
    typePicker: 'chips',
    onSaved: refresh,
  });
}

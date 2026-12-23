async function dashboardPage(ctx) {
  const header = pageHeader('Nadzorna ploča', 'Pokrivenost i svježina dokaza');
  ctx.main.innerHTML = header + loading();

  const d = await api.dashboard();
  if (!ctx.isActive()) return;

  const card = (href, label, value, footer) => `
    <a class="card" href="${href}">
      <div class="stat-label">${label}</div>
      <div class="stat-value">${value}</div>
      ${footer}
    </a>`;

  const rows = d.categories.map((k) => {
    const pct = Math.round(k.coveragePercent);
    return `
      <tr class="clickable" data-href="#/catalog?category=${k.id}">
        <td class="rowhead"><a class="name-link" href="#/catalog?category=${k.id}">${esc(k.name)}</a></td>
        <td>${k.obligationCount}</td>
        <td>
          <div class="bar-row" title="${k.covered} od ${obligationCount(k.obligationCount)} pokriveno">
            <div class="bar"><span style="width:${pct}%"></span></div>
            <span class="bar-pct">${pct}%</span>
          </div>
        </td>
        <td>${statusBadge(k.status)}</td>
      </tr>`;
  }).join('');

  ctx.main.innerHTML = header + `
    <div class="cards">
      ${card('#/catalog', 'Pokrivenost obveza', `${Math.round(d.coveragePercent)}%`,
        `<span class="muted small">${d.coveredObligations} od ${obligationCount(d.totalObligations)}</span>`)}
      ${card('#/catalog?status=Valid', 'Valjano', d.valid,
        '<span class="badge ok">Zeleno</span>')}
      ${card('#/catalog?status=ExpiringSoon', 'Uskoro ističe', d.expiringSoon,
        '<span class="badge warn">Žuto</span>')}
      ${card('#/catalog?status=Problem', 'Isteklo ili nedostaje', d.expiredOrMissing,
        '<span class="badge bad">Crveno</span>')}
    </div>

    <div class="table-wrap">
      <table>
        <thead>
          <tr><th style="width:30%">Kategorija</th><th>Obveze</th><th style="width:38%">Pokrivenost</th><th>Status</th></tr>
        </thead>
        <tbody>${rows || '<tr><td colspan="4" class="empty">Nema obveza.</td></tr>'}</tbody>
      </table>
    </div>
    <p class="muted small">
      Pokriveno = obveza ima dokaz koji još vrijedi. „Uskoro ističe” = rok valjanosti unutar ${d.expiringSoonDays} dana.
      Status kategorije je najlošiji status među njezinim obvezama.
    </p>`;

  ctx.main.querySelectorAll('tr[data-href]').forEach((tr) => {
    tr.addEventListener('click', (e) => {
      if (!e.target.closest('a')) location.hash = tr.dataset.href;
    });
  });
}

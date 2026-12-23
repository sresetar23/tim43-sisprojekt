async function catalogPage(ctx) {
  const header = pageHeader('Katalog zahtjeva',
    'Obveze iz Zakona o kibernetičkoj sigurnosti (NN 14/2024) i Uredbe (NN 135/2024)');
  ctx.main.innerHTML = header + loading();

  const [obligations, categories] = await Promise.all([api.obligations(), api.categories()]);
  if (!ctx.isActive()) return;

  const filter = {
    category: ctx.query.get('category') || '',
    status: ctx.query.get('status') || '',
    search: ctx.query.get('search') || '',
  };

  ctx.main.innerHTML = header + `
    <div class="filters" style="margin-top:24px">
      <input type="search" id="c-search" placeholder="Traži po oznaci ili nazivu…" value="${esc(filter.search)}">
      <select id="c-category">
        <option value="">Sve kategorije</option>
        ${categories.map((k) => `<option value="${k.id}" ${String(k.id) === filter.category ? 'selected' : ''}>${esc(k.name)}</option>`).join('')}
      </select>
      <select id="c-status">${statusOptions(filter.status)}</select>
    </div>
    <div id="c-table"></div>`;

  const table = ctx.main.querySelector('#c-table');

  function render() {
    const search = filter.search.toLowerCase();
    const visible = obligations.filter((o) =>
      (!filter.category || String(o.categoryId) === filter.category)
      && matchesStatus(o.status, filter.status)
      && (!search || o.code.toLowerCase().includes(search) || o.name.toLowerCase().includes(search)));

    const rows = visible.map((o) => `
      <tr class="clickable" data-id="${o.id}">
        <td class="rowhead nowrap">${esc(o.code)}</td>
        <td><a class="name-link" href="#/obligations/${o.id}">${esc(o.name)}</a></td>
        <td class="muted">${esc(o.category)}</td>
        <td class="nowrap">${o.reviewIntervalMonths} mj.</td>
        <td>${o.evidenceCount}</td>
        <td class="nowrap">${formatDate(o.validUntil)}</td>
        <td>${statusBadge(o.status)}</td>
      </tr>`).join('');

    table.innerHTML = `
      <div class="table-wrap">
        <table>
          <thead>
            <tr><th>ID</th><th>Obveza</th><th>Kategorija</th><th>Pregled</th><th>Dokazi</th><th>Vrijedi do</th><th>Status</th></tr>
          </thead>
          <tbody>${rows || '<tr><td colspan="7" class="empty">Nijedna obveza ne odgovara filtru.</td></tr>'}</tbody>
        </table>
      </div>
      <p class="muted small">Prikazano: ${obligationCount(visible.length)} od ${obligations.length}.</p>`;

    replaceQuery(filter);
  }

  ctx.main.querySelector('#c-search').addEventListener('input', (e) => { filter.search = e.target.value.trim(); render(); });
  ctx.main.querySelector('#c-category').addEventListener('change', (e) => { filter.category = e.target.value; render(); });
  ctx.main.querySelector('#c-status').addEventListener('change', (e) => { filter.status = e.target.value; render(); });

  table.addEventListener('click', (e) => {
    const tr = e.target.closest('tr[data-id]');
    if (tr && !e.target.closest('a')) location.hash = `#/obligations/${tr.dataset.id}`;
  });

  render();
}

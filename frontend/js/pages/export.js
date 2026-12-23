async function exportPage(ctx) {
  const header = pageHeader('Izvoz za reviziju', 'Odaberi obveze i generiraj ZIP paket');
  ctx.main.innerHTML = header + loading();

  const obligations = await api.obligations();
  if (!ctx.isActive()) return;

  const selected = new Set();

  const rows = obligations.map((o) => `
    <tr>
      <td class="check"><input type="checkbox" data-id="${o.id}" aria-label="Odaberi ${esc(o.code)}"></td>
      <td class="rowhead nowrap">${esc(o.code)}</td>
      <td><a class="name-link" href="#/obligations/${o.id}" style="font-weight:400">${esc(o.name)}</a></td>
      <td>${o.evidenceCount}</td>
      <td>${statusBadge(o.status)}</td>
    </tr>`).join('');

  ctx.main.innerHTML = header + `
    <div class="grid-2">
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th class="check"><input type="checkbox" id="x-all" aria-label="Odaberi sve"></th>
              <th>ID</th><th>Obveza</th><th>Dokazi</th><th>Status</th>
            </tr>
          </thead>
          <tbody>${rows || '<tr><td colspan="5" class="empty">Nema obveza.</td></tr>'}</tbody>
        </table>
      </div>

      <aside class="card">
        <h2>Sadržaj paketa</h2>
        <ul class="list package">
          <li>Datoteke dokaza</li>
          <li>manifest.json (ID obveze, vrsta, datum, vlasnik)</li>
          <li>index.html (pregled po obvezama)</li>
        </ul>
        <p class="muted" id="x-selected"></p>
        <div class="alert" id="x-error" hidden></div>
        <button class="btn" type="button" id="x-generate">Generiraj ZIP</button>
      </aside>
    </div>`;

  const all = ctx.main.querySelector('#x-all');
  const boxes = [...ctx.main.querySelectorAll('tbody input[type=checkbox]')];
  const selectedEl = ctx.main.querySelector('#x-selected');
  const button = ctx.main.querySelector('#x-generate');
  const errorEl = ctx.main.querySelector('#x-error');

  function update() {
    const n = selected.size;
    selectedEl.textContent = `Odabrano: ${obligationCount(n)}`;
    button.disabled = n === 0;
    all.checked = n > 0 && n === boxes.length;
    all.indeterminate = n > 0 && n < boxes.length;
  }

  boxes.forEach((b) => b.addEventListener('change', () => {
    const id = Number(b.dataset.id);
    if (b.checked) selected.add(id); else selected.delete(id);
    update();
  }));

  all.addEventListener('change', () => {
    boxes.forEach((b) => {
      b.checked = all.checked;
      const id = Number(b.dataset.id);
      if (all.checked) selected.add(id); else selected.delete(id);
    });
    update();
  });

  button.addEventListener('click', async () => {
    errorEl.hidden = true;
    button.disabled = true;
    button.textContent = 'Generiranje…';
    try {
      const { blob, name } = await api.exportZip([...selected]);
      downloadBlob(blob, name);
      toast(`Paket ${name} je preuzet.`);
    } catch (err) {
      errorEl.textContent = err.message;
      errorEl.hidden = false;
    } finally {
      button.textContent = 'Generiraj ZIP';
      update();
    }
  });

  update();
}

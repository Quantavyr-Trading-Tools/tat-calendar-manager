(() => {
  const byId = id => document.getElementById(id);
  const fed = byId('fed');
  const cpi = byId('cpi');

  function updatePlan() {
    const decision = (id, skip) => {
      const cell = byId(id);
      cell.textContent = skip ? 'No Trade' : 'Normal';
      cell.classList.toggle('blocked', skip);
    };
    decision('a-cpi', cpi.checked);
    decision('a-fed', fed.checked);
    decision('b-fed', fed.checked);
    const common = Number(fed.checked);
    byId('plan-summary').textContent = 'Days skipped by A: ' + (common + Number(cpi.checked)) +
      ' · Days skipped by B: ' + common;
  }

  byId('sample').addEventListener('change', updatePlan);
  byId('reset-plan').addEventListener('click', () => {
    fed.checked = true;
    cpi.checked = false;
    updatePlan();
  });
  updatePlan();
  byId('sample-intro').hidden = byId('sample').hidden = false;

  const dialog = byId('zoom');
  if (!dialog.showModal) return;
  const image = dialog.querySelector('img');
  document.querySelectorAll('.shot-link').forEach(link => {
    link.addEventListener('click', event => {
      if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      dialog.dispatchEvent(new Event('open-image'));
      image.alt = link.querySelector('img').alt;
      image.src = link.href;
      dialog.showModal();
      image.parentElement.scrollTo(0, 0);
    });
  });
})();

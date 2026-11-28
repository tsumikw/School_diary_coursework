document.querySelectorAll('form[data-confirm]').forEach(form => {
  form.addEventListener('submit', event => {
    if (!window.confirm(form.dataset.confirm)) event.preventDefault();
  });
});
document.querySelectorAll('[data-table-search]').forEach(input => {
  input.addEventListener('input', () => {
    const table = document.getElementById(input.dataset.tableSearch);
    const text = input.value.toLocaleLowerCase('ru');
    table?.querySelectorAll('tbody tr').forEach(row => {
      row.hidden = !row.textContent.toLocaleLowerCase('ru').includes(text);
    });
  });
});
document.querySelectorAll('nav a').forEach(link => {
  if (link.pathname + link.search === location.pathname + location.search) {
    link.classList.add('active');
    link.setAttribute('aria-current', 'page');
  }
});

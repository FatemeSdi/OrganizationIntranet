for (const form of document.querySelectorAll('form[data-library-filters]')) {
    const group = form.querySelector('[data-library-group]');
    const category = form.querySelector('[data-library-category]');
    const options = form.querySelector('template[data-library-options]').content.querySelectorAll('option');

    function updateCategories() {
        const selected = category.value;
        const allowed = Array.from(options).filter(option =>
            !option.dataset.group || !group.value || option.dataset.group === group.value);
        category.replaceChildren(...allowed.map(option => option.cloneNode(true)));
        category.value = allowed.some(option => option.value === selected) ? selected : '';
    }

    group.addEventListener('change', updateCategories);
    window.addEventListener('pageshow', updateCategories);
    updateCategories();
}

for (const select of document.querySelectorAll('select[data-submit-on-change]')) {
    select.addEventListener('change', () => select.form.requestSubmit());
}

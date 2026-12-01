const supportModal = document.getElementById('supportModal');
for (const trigger of document.querySelectorAll('[data-portal-support]')) {
    trigger.addEventListener('click', event => {
        event.preventDefault();
        if (!supportModal.open) supportModal.showModal();
    });
}
supportModal.addEventListener('click', event => {
    if (event.target !== supportModal) return;
    const bounds = supportModal.getBoundingClientRect();
    if (event.clientX < bounds.left || event.clientX > bounds.right ||
        event.clientY < bounds.top || event.clientY > bounds.bottom) supportModal.close();
});

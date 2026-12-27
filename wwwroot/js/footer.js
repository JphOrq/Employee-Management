(() => {
    const footer = document.querySelector('.main-footer.reveal');
    if (!footer || !('IntersectionObserver' in window)) return;

    const observer = new IntersectionObserver(([entry]) => {
        if (entry.isIntersecting) {
            footer.classList.add('is-revealed');
            observer.disconnect();
        }
    });
    observer.observe(footer);
})();

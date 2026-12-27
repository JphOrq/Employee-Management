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

(() => {
    const backToTop = document.querySelector('#back-to-top');
    if (!backToTop) return;

    const composer = document.querySelector('[data-update-form]');
    const scrollRoot = document.scrollingElement ?? document.documentElement;
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

    const updateBackToTop = () => {
        const scrollRange = scrollRoot.scrollHeight - scrollRoot.clientHeight;
        const scrollTop = scrollRoot.scrollTop;
        const progress = scrollRange > 0 ? Math.max(0, Math.min(100, scrollTop / scrollRange * 100)) : 0;
        const bounds = composer?.getBoundingClientRect();
        const coversComposer = bounds && bounds.right > window.innerWidth - 72
            && bounds.top < window.innerHeight && bounds.bottom > window.innerHeight - 72;

        backToTop.hidden = scrollRange <= 0 || scrollTop < 250 || Boolean(coversComposer);
        backToTop.style.setProperty('--scroll-progress', `${Math.round(progress)}%`);
    };

    window.addEventListener('scroll', updateBackToTop, { passive: true });
    window.addEventListener('resize', updateBackToTop);
    window.addEventListener('pageshow', updateBackToTop);
    if ('ResizeObserver' in window) {
        new ResizeObserver(updateBackToTop).observe(document.body);
    }
    backToTop.addEventListener('click', event => {
        if (event.detail === 0) {
            const target = document.querySelector('.skip-link') ?? document.querySelector('.navbar-brand');
            target?.focus({ preventScroll: true });
        }
        window.scrollTo({ top: 0, behavior: reducedMotion.matches ? 'instant' : 'smooth' });
    });
    updateBackToTop();
})();

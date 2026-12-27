(() => {
    const notice = document.querySelector('.login-retry');
    const form = notice.closest('form');
    const username = form.elements.namedItem('UserName');
    const button = form.querySelector('button[type="submit"]');
    const clock = notice.querySelector('time');
    const progress = notice.querySelector('progress');
    const deadline = Date.now() + Number(notice.dataset.ms);

    function update() {
        const ms = Math.max(0, deadline - Date.now());
        const sameUser = username.value.trim().toUpperCase() === notice.dataset.user.toUpperCase();
        notice.hidden = !sameUser;
        button.disabled = sameUser && ms > 0;
        if (!ms) {
            clearInterval(interval);
            notice.classList.add('ready');
            notice.querySelector('[role="status"]').textContent = 'You can sign in now to request a new code.';
            progress.hidden = true;
            return;
        }
        const seconds = Math.ceil(ms / 1000);
        clock.textContent = seconds === 60 ? '01:00' : '00:' + String(seconds).padStart(2, '0');
        progress.value = ms;
    }

    const interval = setInterval(update, 250);
    username.addEventListener('input', update);
    window.addEventListener('pageshow', update);
    update();
})();

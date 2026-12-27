(() => {
    const form = document.getElementById('otp-form');
    const boxes = Array.from(form.querySelectorAll('.otp-code'));
    const timer = form.querySelector('time');
    const deadline = Date.now() + Number(timer.dataset.ms);

    function fill(index, text) {
        const digits = text.replace(/[^0-9]/g, '').slice(0, boxes.length);
        if (digits.length === boxes.length) index = 0;
        for (const digit of digits) {
            if (!boxes[index]) break;
            boxes[index++].value = digit;
        }
        const next = boxes[Math.min(index, boxes.length - 1)];
        next.focus();
        next.select();
    }

    boxes.forEach((box, index) => {
        box.addEventListener('focus', () => box.select());
        box.addEventListener('input', () => {
            const value = box.value;
            if (!value) return;
            box.value = '';
            fill(index, value);
        });
        box.addEventListener('paste', event => {
            event.preventDefault();
            fill(index, event.clipboardData.getData('text'));
        });
        box.addEventListener('keydown', event => {
            if (event.key === 'Backspace' && !box.value && index > 0) {
                event.preventDefault();
                boxes[index - 1].value = '';
                boxes[index - 1].focus();
            } else if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
                event.preventDefault();
                boxes[index + (event.key === 'ArrowLeft' ? -1 : 1)]?.focus();
            }
        });
    });

    function tick() {
        const seconds = Math.max(0, Math.ceil((deadline - Date.now()) / 1000));
        timer.textContent = [Math.floor(seconds / 60), seconds % 60]
            .map(n => String(n).padStart(2, '0')).join(':');
        timer.parentElement.classList.toggle('urgent', seconds <= 60);
        if (!seconds) {
            clearInterval(interval);
            for (const box of boxes) box.disabled = true;
            form.querySelector('button').disabled = true;
            document.getElementById('otp-feedback').hidden = true;
            document.getElementById('otp-expired').hidden = false;
        }
    }
    const interval = setInterval(tick, 250);
    window.addEventListener('pageshow', tick);
    tick();
})();

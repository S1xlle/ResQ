// Loading state: after a form is sent, its button shows a spinner and can't be pressed twice.
document.addEventListener('submit', e => {
    setTimeout(() => {
        if (e.defaultPrevented) return;
        const button = e.submitter;
        if (!button || button.classList.contains('dropdown-item')) return;
        button.disabled = true;
        button.insertAdjacentHTML('afterbegin', '<span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>');
    });
});
window.addEventListener('pageshow', e => { if (e.persisted) location.reload(); });

// Response-time countdown (SLA): "12 min left" turns orange near the end and red when late.
(function () {
    const items = () => document.querySelectorAll('.sla[data-due]');
    function tick() {
        items().forEach(el => {
            const left = (new Date(el.dataset.due) - Date.now()) / 60000;
            const text = el.querySelector('.sla-text');
            const t = resq.t, fmt = m => m >= 1440 ? Math.floor(m / 1440) + ' ' + t('d') + ' ' + Math.floor(m % 1440 / 60) + ' ' + t('h') : m >= 60 ? Math.floor(m / 60) + ' ' + t('h') + ' ' + Math.floor(m % 60) + ' ' + t('min') : Math.max(1, Math.ceil(m)) + ' ' + t('min');
            text.textContent = left >= 0 ? fmt(left) + ' ' + t('left to respond') : t('Late by') + ' ' + fmt(-left);
            el.classList.toggle('sla-late', left < 0);
            el.classList.toggle('sla-soon', left >= 0 && left < 10);
        });
    }
    tick(); setInterval(tick, 15000);
})();

// Cards, tiles and tables slide in softly when they come into view (one after another).
(function () {
    if (!('IntersectionObserver' in window) || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    const els = document.querySelectorAll('main .card, main .stat, main .step-card, main .cat-tile, main .rep-card, main .pulse');
    const io = new IntersectionObserver(entries => entries.forEach(e => {
        if (!e.isIntersecting) return;
        e.target.classList.add('in'); io.unobserve(e.target);
    }), { threshold: .08 });
    els.forEach((el, k) => {
        if (el.getBoundingClientRect().top < innerHeight) { el.style.transitionDelay = Math.min(k, 8) * 60 + 'ms'; }
        el.classList.add('reveal'); io.observe(el);
    });
})();

// Command center: numbers count up from 0, and a live clock ticks.
(function () {
    document.querySelectorAll('main [data-count]').forEach(el => {
        const to = parseInt(el.dataset.count) || 0, start = performance.now();
        if (matchMedia('(prefers-reduced-motion: reduce)').matches || to === 0) return;
        const step = now => { const k = Math.min(1, (now - start) / 1100); el.textContent = Math.round(to * (1 - Math.pow(1 - k, 3))); if (k < 1) requestAnimationFrame(step); };
        el.textContent = '0'; requestAnimationFrame(step);
    });
    const clock = document.getElementById('cc-clock');
    if (clock) { const tick = () => clock.textContent = '· ' + new Date().toLocaleTimeString(document.documentElement.lang === 'ar' ? 'ar' : 'en-GB', { hour: '2-digit', minute: '2-digit', second: '2-digit' }); tick(); setInterval(tick, 1000); }
})();

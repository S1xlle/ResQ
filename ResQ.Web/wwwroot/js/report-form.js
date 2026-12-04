// Report form: pick the location on the map, search an address, and the "AI suggest" button.
(function () {
    const lat = document.getElementById('Latitude');
    const lng = document.getElementById('Longitude');
    const address = document.getElementById('Address');
    const coords = document.getElementById('coords');
    const headers = { 'Content-Type': 'application/json', 'RequestVerificationToken': window.resq.antiforgery };
    const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    // ---- Map (OpenStreetMap tiles) ----
    const hasPoint = parseFloat(lat.value) !== 0 || parseFloat(lng.value) !== 0;
    const start = hasPoint ? [parseFloat(lat.value), parseFloat(lng.value)] : [25.2854, 51.5310]; // Doha
    const map = L.map('pick-map').setView(start, hasPoint ? 16 : 12);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19, attribution: '&copy; OpenStreetMap contributors'
    }).addTo(map);
    let marker = hasPoint ? L.marker(start).addTo(map) : null;

    function setPoint(a, b, lookup) {
        document.getElementById('wiz-error').textContent = '';
        lat.value = a.toFixed(6);
        lng.value = b.toFixed(6);
        coords.textContent = `${resq.t('Coordinates')}: ${lat.value}, ${lng.value}`;
        if (marker) marker.setLatLng([a, b]); else marker = L.marker([a, b]).addTo(map);
        nearby(lat.value, lng.value);
        if (lookup) {
            address.value = ''; // never keep the old address with a new point
            fetch(`/Reports/Reverse?lat=${lat.value}&lon=${lng.value}`)
                .then(r => r.json()).then(d => { if (d && d.address) address.value = d.address.substring(0, 300); })
                .catch(() => { });
        }
    }
    // ---- "Me too": maybe someone already reported this problem nearby ----
    async function nearby(a, b) {
        const box = document.getElementById('nearby');
        if (!box) return;
        let list = [];
        try { const r = await fetch(`/Reports/Nearby?lat=${a}&lon=${b}`); list = r.ok ? await r.json() : []; } catch { }
        // same type of problem only (if a type is chosen)
        const cat = parseInt(document.getElementById('CategoryId').value) || 0;
        list = list.filter(n => !n.isMine && (cat === 0 || n.categoryId === cat));
        if (list.length === 0) { box.innerHTML = ''; return; }
        box.innerHTML = `<div class="nearby"><div class="fw-bold mb-1"><i class="bi bi-people-fill text-danger"></i> ${resq.t('Already reported nearby. Is it the same problem?')}</div>
            <div class="small text-muted mb-2">${resq.t('Press Me too instead of sending a new report. More people = faster help.')}</div>
            ${list.map(n => `<div class="nearby-item"><div><b>${esc(n.title)}</b>
                <div class="small text-muted">${esc(resq.t(n.category))} · ${n.distanceMeters} m · ${esc(resq.t(n.status))} · <span data-c="${n.id}">${n.confirmCount}</span> ${resq.t('confirmed')}</div></div>
                <button type="button" class="btn btn-sm ${n.confirmedByMe ? 'metoo done' : 'btn-danger metoo'}" data-id="${n.id}" ${n.confirmedByMe ? 'disabled' : ''}>
                ${n.confirmedByMe ? '<i class="bi bi-check2"></i> ' + resq.t('Confirmed') : '<i class="bi bi-hand-thumbs-up"></i> ' + resq.t('Me too')}</button></div>`).join('')}</div>`;
        box.querySelectorAll('button[data-id]').forEach(btn => btn.addEventListener('click', async () => {
            btn.disabled = true;
            const r = await fetch('/Reports/Confirm?id=' + btn.dataset.id, { method: 'POST', headers });
            const d = await r.json().catch(() => ({}));
            if (!r.ok) { btn.disabled = false; document.getElementById('wiz-error').textContent = d.message || ''; return; }
            btn.className = 'btn btn-sm metoo done';
            btn.innerHTML = '<i class="bi bi-check2"></i> ' + resq.t('Confirmed');
            box.querySelector(`[data-c="${btn.dataset.id}"]`).textContent = d.confirmCount;
            const msg = document.createElement('div');
            msg.className = 'alert alert-success mt-2 mb-0 small';
            msg.innerHTML = `<i class="bi bi-heart-fill"></i> ${resq.t('Thank you! Your voice was added.')} ${d.priorityRaised ? resq.t('The priority went up to') + ' <b>' + resq.t(d.priorityName) + '</b>.' : ''} <a href="/Reports">${resq.t('Back to my reports')}</a>`;
            box.querySelector('.nearby').appendChild(msg);
        }));
    }

    if (hasPoint) coords.textContent = `${resq.t('Coordinates')}: ${lat.value}, ${lng.value}`;
    map.on('click', e => setPoint(e.latlng.lat, e.latlng.lng, true));

    // ---- Address search (Nominatim, through our API) ----
    const results = document.getElementById('geo-results');
    async function search() {
        const q = document.getElementById('geo-q').value.trim();
        if (q.length < 3) return;
        results.innerHTML = `<div class="list-group-item small text-muted">${resq.t('Searching…')}</div>`;
        const r = await fetch('/Reports/Geocode?q=' + encodeURIComponent(q));
        const list = r.ok ? await r.json() : [];
        results.innerHTML = list.length === 0
            ? `<div class="list-group-item small text-muted">${resq.t('No address found.')}</div>`
            : list.map((g, k) => `<button type="button" class="list-group-item list-group-item-action small" data-k="${k}">${esc(g.displayName)}</button>`).join('');
        results.querySelectorAll('button').forEach(b => b.addEventListener('click', () => {
            const g = list[b.dataset.k];
            setPoint(g.latitude, g.longitude, false);
            address.value = g.displayName.substring(0, 300);
            map.setView([g.latitude, g.longitude], 17);
            results.innerHTML = '';
        }));
    }
    document.getElementById('geo-btn').addEventListener('click', search);
    document.getElementById('geo-q').addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); search(); } });

    // ---- AI suggest ----
    document.getElementById('ai-suggest').addEventListener('click', async () => {
        const out = document.getElementById('ai-result');
        const title = document.getElementById('Title').value.trim();
        const description = document.getElementById('Description').value.trim();
        if (title.length < 3 || description.length < 5) { out.innerHTML = `<span class="text-danger">${resq.t('Write the title and details first.')}</span>`; return; }
        out.textContent = resq.t('Asking the AI…');
        const r = await fetch('/Reports/Suggest', { method: 'POST', headers, body: JSON.stringify({ title, description }) });
        if (!r.ok) { out.innerHTML = `<span class="text-danger">${resq.t('AI suggestion is not available now.')}</span>`; return; }
        const s = await r.json();
        const select = document.getElementById('CategoryId');
        const option = [...select.options].find(o => o.dataset.en === s.category);
        if (option) { select.value = option.value; window.resqPick(option.value); }
        const pct = Math.round((s.confidence || 0) * 100);
        out.innerHTML = `<i class="bi bi-stars text-danger"></i> ${resq.t('Suggested')}: <b>${esc(resq.t(s.category))}</b> (${pct}% ${resq.t('confidence')}${s.source === 'Fallback' ? ', ' + resq.t('keyword rules') : ''}). ${esc(s.reason || '')} <span class="text-muted">${resq.t('You can change it.')}</span>`;
    });

    // ---- Category cards (they drive the hidden select) ----
    const select = document.getElementById('CategoryId');
    const picks = [...document.querySelectorAll('.cat-pick')];
    window.resqPick = id => picks.forEach(b => {
        const on = b.dataset.id === String(id);
        b.classList.toggle('on', on);
        b.setAttribute('aria-pressed', on);
    });
    picks.forEach(b => b.addEventListener('click', () => { select.value = b.dataset.id; window.resqPick(b.dataset.id); }));
    window.resqPick(select.value);

    // ---- 3 steps (wizard) ----
    const wizard = document.getElementById('wizard');
    const form = document.getElementById('report-form');
    const steps = [...wizard.querySelectorAll('.wiz-step')];
    const dots = [...wizard.querySelectorAll('.wiz-dot')];
    const error = document.getElementById('wiz-error');
    const back = document.getElementById('wiz-back'), next = document.getElementById('wiz-next'), submit = document.getElementById('wiz-submit');
    let current = 1;
    wizard.classList.add('js-wiz');

    function problem(step) {
        if (step === 1) {
            if (document.getElementById('Title').value.trim().length < 3) return resq.t('Write what happened (at least 3 letters).');
            if (document.getElementById('Description').value.trim().length < 5) return resq.t('Write more details (at least 5 letters).');
            if (!(parseInt(select.value) > 0)) return resq.t('Choose the type of problem.');
        }
        if (step === 2 && !(parseFloat(lat.value) || parseFloat(lng.value))) return resq.t('Choose the place on the map.');
        return '';
    }
    function show(n) {
        current = n;
        error.textContent = '';
        steps.forEach(s => s.classList.toggle('on', +s.dataset.step === n));
        dots.forEach(d => d.classList.toggle('on', +d.dataset.go <= n));
        back.style.visibility = n === 1 ? 'hidden' : 'visible';
        next.classList.toggle('d-none', n === 3);
        submit.classList.toggle('d-none', n !== 3);
        if (n === 2) setTimeout(() => map.invalidateSize(), 50); // the map was hidden
    }
    function go(n) {
        for (let k = 1; k < n; k++) {
            const p = problem(k);
            if (p) { show(k); error.textContent = p; return false; }
        }
        show(n);
        return true;
    }
    next.addEventListener('click', () => go(current + 1));
    back.addEventListener('click', () => show(current - 1));
    dots.forEach(d => d.addEventListener('click', () => go(+d.dataset.go)));
    form.addEventListener('submit', e => { if (current !== 3 || !go(3)) { e.preventDefault(); if (current < 3) go(current + 1); } });

    // ---- Photo preview ----
    const photo = document.getElementById('Photo'), preview = document.getElementById('photo-preview');
    if (photo) photo.addEventListener('change', () => {
        const f = photo.files[0];
        preview.classList.toggle('d-none', !f);
        if (f) preview.src = URL.createObjectURL(f);
    });

    // ---- "Snap to report": the AI looks at the photo and fills the form ----
    // Two cases: the AI fills it (the citizen can still change anything), or it can't, and the citizen fills it by hand.
    const snapFile = document.getElementById('snap-file');
    if (snapFile) snapFile.addEventListener('change', async () => {
        const f = snapFile.files[0], box = document.getElementById('snap-status');
        if (!f) return;
        // The same photo is attached to the report (step 3), so the citizen doesn't choose it twice.
        if (photo) { try { const dt = new DataTransfer(); dt.items.add(f); photo.files = dt.files; photo.dispatchEvent(new Event('change')); } catch { } }
        const url = URL.createObjectURL(f);
        const manual = msg => box.innerHTML = `<div class="snap-res warn"><img src="${url}" alt="" /><div><b><i class="bi bi-pencil-square"></i> ${resq.t('Fill it yourself')}</b><span>${resq.t(msg)}</span></div></div>`;
        if (f.size > 5 * 1024 * 1024) { box.innerHTML = `<div class="text-danger small mt-2">${resq.t('The photo must be 5 MB or less.')}</div>`; return; }
        box.innerHTML = `<div class="snap-scan"><img src="${url}" alt="" /><span class="snap-line"></span><b><i class="bi bi-stars"></i> ${resq.t('The AI is looking at your photo…')}</b></div>`;
        snapFile.disabled = true;
        let d = null;
        try {
            // Send a smaller copy (max 1024 px) so the AI answers faster. The full photo stays attached to the report.
            let small = f;
            try {
                const bmp = await createImageBitmap(f), k = Math.min(1, 1024 / Math.max(bmp.width, bmp.height));
                const cv = document.createElement('canvas'); cv.width = Math.round(bmp.width * k); cv.height = Math.round(bmp.height * k);
                cv.getContext('2d').drawImage(bmp, 0, 0, cv.width, cv.height);
                const blob = await new Promise(r => cv.toBlob(r, 'image/jpeg', 0.82));
                if (blob) small = new File([blob], 'photo.jpg', { type: 'image/jpeg' });
            } catch { }
            const fd = new FormData(); fd.append('file', small);
            const r = await fetch('/Reports/Snap', { method: 'POST', headers: { 'RequestVerificationToken': window.resq.antiforgery }, body: fd });
            d = r.ok ? await r.json() : null;
            if (!r.ok) { const e = await r.json().catch(() => ({})); snapFile.disabled = false; return manual(e.message || 'The AI could not read the photo now.'); }
        } catch { snapFile.disabled = false; return manual('The AI could not read the photo now.'); }
        snapFile.disabled = false;
        if (!d || !d.available) return manual('The AI could not read the photo now.');
        if (!d.isIncident) return manual('We could not see a problem in this photo.');

        // Type the answer into the form, letter by letter.
        const type = async (el, text) => { el.value = ''; for (const ch of text) { el.value += ch; await new Promise(r => setTimeout(r, 12)); } };
        await type(document.getElementById('Title'), d.title || '');
        await type(document.getElementById('Description'), d.description || '');
        const option = [...select.options].find(o => o.dataset.en === d.category);
        if (option) { select.value = option.value; window.resqPick(option.value); }
        const pr = { Critical: 'pr-critical', High: 'pr-high', Medium: 'pr-medium', Low: 'pr-low' }[d.priority] || '';
        box.innerHTML = `<div class="snap-res"><img src="${url}" alt="" /><div>
            <b><i class="bi bi-check-circle-fill"></i> ${resq.t('Filled by AI')} · ${Math.round((d.confidence || 0) * 100)}% ${resq.t('confidence')}</b>
            <span>${d.category ? resq.t('Type') + ': <b>' + esc(resq.t(d.category)) + '</b>' : ''} ${d.priority ? ' · ' + resq.t('Danger level') + ': <span class="badge pr ' + pr + '">' + esc(resq.t(d.priority)) + '</span>' : ''}</span>
            <span class="text-muted">${resq.t('Check it. You can change anything.')}</span></div></div>
            ${d.safetyTip ? `<div class="snap-tip"><i class="bi bi-shield-fill-exclamation"></i> <span><b>${resq.t('Stay safe')}:</b> ${esc(d.safetyTip)}</span></div>` : ''}`;
    });

    // After a server error, open the step that has it.
    const bad = wizard.querySelector('.field-validation-error');
    show(bad ? +bad.closest('.wiz-step').dataset.step : 1);
})();

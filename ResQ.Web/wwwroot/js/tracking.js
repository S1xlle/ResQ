// Live tracking (like a delivery app): the team moves on the map, with distance and time to arrive.
(function () {
    const card = document.querySelector('.track-card');
    if (!card || typeof L === 'undefined') return;
    const incidentId = +card.dataset.incident, url = card.dataset.url;
    const $ = s => card.querySelector(s);
    const map = L.map(card.querySelector('.track-map'), { zoomControl: false });
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }).addTo(map);
    const pin = L.divIcon({ className: '', html: '<div class="pin-incident"><i class="bi bi-exclamation-lg"></i></div>', iconSize: [34, 34], iconAnchor: [17, 34] });
    const truck = L.divIcon({ className: '', html: '<div class="pin-team"><i class="bi bi-truck"></i></div>', iconSize: [40, 40], iconAnchor: [20, 20] });
    let incident, team, line, data, first = true;

    const rad = d => d * Math.PI / 180;
    const meters = (a, b, c, d) => { const R = 6371000, x = rad(c - a), y = rad(d - b); const h = Math.sin(x / 2) ** 2 + Math.cos(rad(a)) * Math.cos(rad(c)) * Math.sin(y / 2) ** 2; return R * 2 * Math.atan2(Math.sqrt(h), Math.sqrt(1 - h)); };
    const eta = m => m < 80 ? 0 : Math.ceil(m * 1.3 / 1000 / 40 * 60) + 1; // same rule as the API

    function draw(lat, lng, live, name) {
        if (!incident) { incident = L.marker([data.incidentLatitude, data.incidentLongitude], { icon: pin }).addTo(map); map.setView(incident.getLatLng(), 14); }
        if (name) $('[data-team]').textContent = name;
        if (lat == null) { $('[data-eta]').textContent = '–'; $('[data-dist]').textContent = resq.t('The team location will appear here.'); card.classList.remove('is-live'); return; }
        const p = [lat, lng];
        if (team) team.setLatLng(p); else team = L.marker(p, { icon: truck, zIndexOffset: 500 }).addTo(map);
        if (line) line.setLatLngs([p, incident.getLatLng()]); else line = L.polyline([p, incident.getLatLng()], { color: '#CC5500', weight: 4, dashArray: '8 8' }).addTo(map);
        const m = meters(lat, lng, data.incidentLatitude, data.incidentLongitude), e = eta(m);
        $('[data-eta]').textContent = e === 0 ? resq.t('Here') : e;
        $('.eta-label').textContent = e === 0 ? resq.t('the team has arrived') : resq.t('minutes away');
        $('[data-dist]').textContent = (m / 1000).toFixed(m < 10000 ? 2 : 1) + ' km' + (live ? ' · live GPS' : ' · from the station');
        card.classList.toggle('is-live', !!live);
        if (first) { map.fitBounds(L.latLngBounds([p, incident.getLatLng()]), { padding: [40, 40], maxZoom: 16 }); first = false; }
        const nav = $('[data-navigate]');
        if (nav) nav.href = `https://www.google.com/maps/dir/?api=1&origin=${lat},${lng}&destination=${data.incidentLatitude},${data.incidentLongitude}`;
    }

    async function load() {
        const r = await fetch(url, { credentials: 'same-origin' });
        if (!r.ok) return;
        data = await r.json();
        draw(data.teamLatitude, data.teamLongitude, data.liveLocation, data.teamName);
        const nav = $('[data-navigate]');
        if (nav && !nav.href) nav.href = `https://www.google.com/maps/dir/?api=1&destination=${data.incidentLatitude},${data.incidentLongitude}`;
    }
    load();
    setInterval(load, 30000); // safety net; live updates come from SignalR
    document.addEventListener('resq:teamLocation', e => { if (e.detail.incidentId === incidentId && data) draw(+e.detail.latitude, +e.detail.longitude, true, data.teamName); });

    // ---- team phone: share the GPS position ----
    const share = $('[data-share]'), status = $('[data-share-status]');
    if (!share) return;
    const headers = { 'Content-Type': 'application/json', 'RequestVerificationToken': window.resq.antiforgery };
    const send = (lat, lng) => fetch('/Team/Location', { method: 'POST', headers, credentials: 'same-origin', body: JSON.stringify({ latitude: +lat.toFixed(6), longitude: +lng.toFixed(6) }) })
        .then(r => { if (r.ok) draw(lat, lng, true, data && data.teamName); });
    let watch = null, lastSent = 0;
    share.addEventListener('click', () => {
        if (watch !== null) { navigator.geolocation.clearWatch(watch); watch = null; share.innerHTML = '<i class="bi bi-broadcast"></i> ' + resq.t('Share my location'); status.textContent = resq.t('Stopped.'); return; }
        if (!navigator.geolocation) { status.textContent = resq.t('This browser cannot share the location.'); return; }
        status.textContent = resq.t('Asking for permission…');
        watch = navigator.geolocation.watchPosition(p => {
            share.innerHTML = '<i class="bi bi-stop-circle"></i> ' + resq.t('Stop sharing');
            status.textContent = resq.t('Sharing live. Accuracy about') + ' ' + Math.round(p.coords.accuracy) + ' m.';
            if (Date.now() - lastSent > 5000) { lastSent = Date.now(); send(p.coords.latitude, p.coords.longitude); }
        }, err => { status.textContent = err.code === 1 ? resq.t('Location permission was refused.') : resq.t('Location not available.'); watch = null; }, { enableHighAccuracy: true, maximumAge: 5000, timeout: 20000 });
    });

    // Demo for the presentation: the team drives from where it is to the incident in about 30 seconds.
    $('[data-demo]').addEventListener('click', async e => {
        e.target.disabled = true;
        await load();
        let lat = data.teamLatitude ?? data.incidentLatitude - 0.03, lng = data.teamLongitude ?? data.incidentLongitude - 0.03;
        const steps = 15, dLat = (data.incidentLatitude - lat) / steps, dLng = (data.incidentLongitude - lng) / steps;
        for (let k = 1; k <= steps; k++) {
            lat += dLat; lng += dLng;
            status.textContent = `${resq.t('Demo drive: step')} ${k} ${resq.t('of')} ${steps}`;
            await send(lat, lng);
            await new Promise(r => setTimeout(r, 2000));
        }
        status.textContent = resq.t('Demo finished: the team arrived.');
        e.target.disabled = false;
    });
})();

// Incidents map: colored markers per category, filters, and popups with details + coordinates.
(function () {
    const colors = {
        1: '#6d4c41',  // Road Damage
        2: '#f9a825',  // Electrical Hazards
        3: '#d32f2f',  // Fire or Smoke
        4: '#1976d2',  // Flooding
        5: '#7b1fa2',  // Infrastructure Damage
        6: '#388e3c',  // Environmental Issues
        7: '#ef6c00',  // Public Safety Concerns
        8: '#546e7a'   // Other
    };
    const colorFor = id => colors[id] || '#455a64';
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    const map = L.map('incident-map').setView([25.2854, 51.5310], 11);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }).addTo(map);
    const layer = L.layerGroup().addTo(map);

    async function load() {
        const q = new URLSearchParams();
        for (const [id, key] of [['f-category', 'categoryId'], ['f-priority', 'priorityId'], ['f-status', 'statusId']]) {
            const v = document.getElementById(id).value;
            if (v) q.set(key, v);
        }
        const r = await fetch('/Map/Data?' + q.toString());
        const list = r.ok ? await r.json() : [];
        layer.clearLayers();
        const seen = {};
        list.forEach(i => {
            seen[i.categoryId] = i.categoryName;
            const link = window.resqMap.detailsUrl ? `<a href="${window.resqMap.detailsUrl}/${i.id}">${resq.t('Open')}</a>` : '';
            L.circleMarker([i.latitude, i.longitude], {
                radius: i.priority === 'Critical' ? 11 : i.priority === 'High' ? 9 : 7,
                color: '#fff', weight: 2, fillColor: colorFor(i.categoryId), fillOpacity: 0.9
            }).bindPopup(`<b>${esc(i.title)}</b><br>${esc(i.referenceNumber)}<br>
                ${esc(resq.t(i.categoryName))} · ${esc(resq.t(i.priority || 'No priority'))} · ${esc(resq.t(i.status))}<br>
                ${esc(i.address || '')}<br><span class="text-muted">${i.latitude}, ${i.longitude}</span><br>${link}`).addTo(layer);
        });
        if (list.length > 0) map.fitBounds(L.latLngBounds(list.map(i => [i.latitude, i.longitude])), { maxZoom: 15, padding: [30, 30] });
        document.getElementById('legend').innerHTML = `${list.length} ${resq.t('incident(s)')} · ` +
            Object.entries(seen).map(([id, name]) => `<span class="me-3"><span class="legend-dot" style="background:${colorFor(+id)}"></span>${esc(resq.t(name))}</span>`).join('');
    }

    ['f-category', 'f-priority', 'f-status'].forEach(id => document.getElementById(id).addEventListener('change', load));
    document.addEventListener('resq:incidentChanged', load); // live refresh for the admin
    load();
})();

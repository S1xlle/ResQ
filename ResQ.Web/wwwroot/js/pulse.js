// Live city pulse: asks the server every 30 seconds and animates what changed.
(function () {
    const box = document.getElementById('pulse');
    if (!box || !window.L) return;
    const t = s => (window.resq && resq.t ? resq.t(s) : s);
    const colors = { 1: '#6c757d', 2: '#f4a100', 3: '#d62828', 4: '#1d7cf2', 5: '#7b4b2a', 6: '#2a9d48', 7: '#8B0000', 8: '#5F5F5F' };
    const icons = { 1: 'bi-cone-striped', 2: 'bi-lightning-charge', 3: 'bi-fire', 4: 'bi-water', 5: 'bi-building', 6: 'bi-tree', 7: 'bi-shield-exclamation', 8: 'bi-three-dots' };
    const map = L.map('pulse-map', { zoomControl: false, attributionControl: true, scrollWheelZoom: false }).setView([25.30, 51.50], 10);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }).addTo(map);
    const layer = L.layerGroup().addTo(map);
    let seen = null, first = true;

    const ago = d => {
        const m = Math.max(0, Math.round((Date.now() - new Date(d.endsWith('Z') ? d : d + 'Z')) / 60000));
        if (m < 1) return t('just now');
        if (m < 60) return m + ' ' + t('min ago');
        if (m < 1440) return Math.round(m / 60) + ' ' + t('h ago');
        return Math.round(m / 1440) + ' ' + t('days ago');
    };
    // Numbers count up (looks alive).
    function count(el, to) {
        if (to === null || to === undefined) { el.textContent = '–'; return; }
        const from = parseInt(el.textContent) || 0, start = performance.now();
        if (from !== to && !first) { el.classList.remove('bump'); void el.offsetWidth; el.classList.add('bump'); }
        const step = now => { const k = Math.min(1, (now - start) / 900); el.textContent = Math.round(from + (to - from) * (1 - Math.pow(1 - k, 3))); if (k < 1) requestAnimationFrame(step); };
        requestAnimationFrame(step);
    }

    async function load() {
        let d;
        try { const r = await fetch('/Home/Pulse'); if (!r.ok) return; d = await r.json(); } catch { return; }
        box.querySelectorAll('[data-k]').forEach(el => count(el, d[el.dataset.k]));
        const key = p => p.latitude + ',' + p.longitude + ',' + p.createdAt;
        layer.clearLayers();
        const pts = [];
        d.recent.forEach((p, k) => {
            const fresh = seen && !seen.has(key(p));
            const recent = Date.now() - new Date(p.createdAt.endsWith('Z') ? p.createdAt : p.createdAt + 'Z') < 24 * 3600e3;
            const html = `<span class="pdot ${recent || fresh ? 'hot' : ''} ${fresh ? 'fresh' : ''}" style="--c:${colors[p.categoryId] || '#CC5500'}"><i class="bi ${icons[p.categoryId] || 'bi-geo'}"></i></span>`;
            L.marker([p.latitude, p.longitude], { icon: L.divIcon({ html, className: '', iconSize: [30, 30], iconAnchor: [15, 15] }) })
                .bindTooltip(`${t(p.category)} · ${t(p.status)} · ${ago(p.createdAt)}`).addTo(layer);
            pts.push([p.latitude, p.longitude]);
        });
        if (first && pts.length) map.fitBounds(pts, { padding: [30, 30], maxZoom: 13 });
        document.getElementById('pulse-feed').innerHTML = d.recent.length === 0
            ? `<li class="text-muted small">${t('Quiet city: no reports in the last 30 days.')}</li>`
            : d.recent.slice(0, 7).map(p => `<li class="${seen && !seen.has(key(p)) ? 'new' : ''}"><span class="fi" style="--c:${colors[p.categoryId] || '#CC5500'}"><i class="bi ${icons[p.categoryId] || 'bi-geo'}"></i></span>
                <div><b>${t(p.category)}</b><div class="small text-muted">${t(p.status)} · ${ago(p.createdAt)}</div></div></li>`).join('');
        seen = new Set(d.recent.map(key));
        document.getElementById('pulse-updated').textContent = t('Updated') + ' ' + new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
        first = false;
    }
    load();
    setInterval(load, 30000);
})();

// Small read-only map on detail pages.
(function () {
    const box = document.getElementById('detail-map');
    if (!box || typeof L === 'undefined') return;
    const p = [parseFloat(box.dataset.lat), parseFloat(box.dataset.lng)];
    const map = L.map(box).setView(p, 16);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }).addTo(map);
    L.marker(p).addTo(map);
})();

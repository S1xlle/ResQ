// Reports page: the "incidents over time" line (Chart.js). The other charts are drawn in HTML/CSS.
// Numbers come from the API (/api/reports/analytics).
(function () {
    const data = JSON.parse(document.getElementById('chart-data').textContent);
    const canvas = document.getElementById('c-time');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    Chart.defaults.font.family = "Inter, Tajawal, system-ui, sans-serif";
    Chart.defaults.color = '#5A6085';
    Chart.defaults.maintainAspectRatio = false;

    // Soft orange glow under the line.
    const glow = {
        id: 'glow',
        beforeDatasetDraw(chart) { const c = chart.ctx; c.save(); c.shadowColor = 'rgba(239,125,11,.55)'; c.shadowBlur = 18; c.shadowOffsetY = 8; },
        afterDatasetDraw(chart) { chart.ctx.restore(); }
    };
    const fill = () => { const g = ctx.createLinearGradient(0, 0, 0, canvas.clientHeight || 300); g.addColorStop(0, 'rgba(239,125,11,.42)'); g.addColorStop(.6, 'rgba(244,202,92,.12)'); g.addColorStop(1, 'rgba(244,202,92,0)'); return g; };
    const stroke = () => { const g = ctx.createLinearGradient(0, 0, canvas.clientWidth || 600, 0); g.addColorStop(0, '#3B4A9C'); g.addColorStop(.5, '#EF7D0B'); g.addColorStop(1, '#F5A524'); return g; };
    const labels = a => a.map(x => x.label), values = a => a.map(x => x.value);
    const lastOnly = c => c.dataIndex === c.dataset.data.length - 1;

    const time = new Chart(canvas, {
        type: 'line',
        plugins: [glow],
        data: { labels: labels(data.daily), datasets: [{
            data: values(data.daily), borderColor: stroke(), borderWidth: 4, backgroundColor: fill(), fill: true, tension: .4, cubicInterpolationMode: 'monotone',
            pointRadius: c => lastOnly(c) ? 7 : 0, pointHoverRadius: 7, pointBackgroundColor: '#fff', pointBorderColor: '#EF7D0B', pointBorderWidth: 3
        }] },
        options: {
            interaction: { mode: 'index', intersect: false },
            animation: { duration: 1400, easing: 'easeOutQuart' },
            plugins: { legend: { display: false }, tooltip: {
                backgroundColor: '#1E2550', titleColor: '#F4CA5C', bodyColor: '#fff', padding: 12, cornerRadius: 12, displayColors: false,
                callbacks: { label: c => c.parsed.y + ' ' + resq.t('incident(s)') } } },
            scales: {
                x: { grid: { display: false }, border: { display: false }, ticks: { maxRotation: 0, autoSkipPadding: 14 } },
                y: { beginAtZero: true, border: { display: false }, grid: { color: 'rgba(38,47,100,.07)', drawTicks: false }, ticks: { precision: 0, padding: 8 } }
            }
        }
    });
    document.querySelectorAll('[data-period]').forEach(b => b.addEventListener('click', () => {
        document.querySelectorAll('[data-period]').forEach(x => x.classList.toggle('active', x === b));
        const items = data[b.dataset.period];
        time.data.labels = labels(items);
        time.data.datasets[0].data = values(items);
        time.update();
    }));
})();

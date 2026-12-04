// The bell: loads my notifications, and updates instantly through SignalR (no page refresh).
(function () {
    const count = document.getElementById('bell-count');
    const list = document.getElementById('bell-list');
    if (!count || !list) return;

    const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    function setCount(n) {
        count.textContent = n > 99 ? '99+' : n;
        count.classList.toggle('d-none', n === 0);
    }

    async function load() {
        const r = await fetch('/Home/Notifications', { credentials: 'same-origin' });
        if (!r.ok) return;
        const data = await r.json();
        setCount(data.unreadCount);
        list.innerHTML = data.items.length === 0
            ? `<div class="text-muted small p-3">${resq.t('No notifications.')}</div>`
            : data.items.map(n => `<div class="bell-item ${n.isRead ? '' : 'unread'}">
                    <div>${esc(n.message)}</div>
                    <div class="text-muted small">${new Date(n.createdAt + (n.createdAt.endsWith('Z') ? '' : 'Z')).toLocaleString()}</div>
                </div>`).join('');
    }

    function toast(text) {
        const el = document.createElement('div');
        el.className = 'toast align-items-center text-bg-dark border-0';
        el.innerHTML = `<div class="d-flex"><div class="toast-body"><i class="bi bi-bell"></i> ${esc(text)}</div>
            <button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button></div>`;
        document.getElementById('toasts').appendChild(el);
        new bootstrap.Toast(el, { delay: 6000 }).show();
    }

    document.getElementById('bell-read-all').addEventListener('click', async () => {
        await fetch('/Home/ReadAllNotifications', { method: 'POST', credentials: 'same-origin', headers: { 'RequestVerificationToken': window.resq.antiforgery } });
        load();
    });

    load();

    // Live connection to the API hub. The short-lived token comes from our own site (same-origin).
    const connection = new signalR.HubConnectionBuilder()
        .withUrl(window.resq.apiBase + '/hubs/notifications', {
            accessTokenFactory: async () => (await (await fetch('/Account/HubToken', { credentials: 'same-origin' })).json()).token
        })
        .withAutomaticReconnect()
        .build();

    connection.on('notification', n => { toast(n.message); load(); });
    connection.on('incidentChanged', e => document.dispatchEvent(new CustomEvent('resq:incidentChanged', { detail: e })));
    connection.on('teamLocation', e => document.dispatchEvent(new CustomEvent('resq:teamLocation', { detail: e })));
    connection.on('assignmentChanged', e => document.dispatchEvent(new CustomEvent('resq:assignmentChanged', { detail: e })));
    connection.start().catch(() => { /* the bell still works without live updates */ });
})();

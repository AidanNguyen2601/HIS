// Cấu hình giao diện: vị trí menu, ẩn / thu gọn, đóng mở nhóm, màu sắc, chữ.
// Nạp trong <head> để áp dụng trước khi trang hiển thị (không bị nháy màu / nháy bố cục).
(function () {
    'use strict';
    const root = document.documentElement;
    const KEY = 'his.ui.' + (root.getAttribute('data-user') || '0');
    const narrow = window.matchMedia('(max-width: 991.98px)');
    const tr = (vi, en) => root.lang === 'en' ? en : vi;

    const DEFAULTS = {
        pos: 'left', hidden: false, mini: false, accordion: false, closed: [],
        accent: '#1d5fd1', menuBg: '#10213d', menuFg: '#d3dcef', pageBg: '#f3f5f9', text: '#212529',
        fontSize: '14', font: 'segoe', theme: 'light'
    };
    const PRESETS = [
        { name: tr('Xanh dương', 'Blue'), accent: '#1d5fd1', menuBg: '#10213d', menuFg: '#d3dcef' },
        { name: tr('Xanh ngọc', 'Teal'), accent: '#0d9488', menuBg: '#0f2f2c', menuFg: '#d1ece8' },
        { name: tr('Xanh lá', 'Green'), accent: '#15803d', menuBg: '#14291c', menuFg: '#d5ead9' },
        { name: tr('Tím', 'Purple'), accent: '#7c3aed', menuBg: '#221a3d', menuFg: '#ddd6f3' },
        { name: tr('Đỏ đô', 'Maroon'), accent: '#b91c1c', menuBg: '#3b1216', menuFg: '#f4dada' },
        { name: tr('Than chì', 'Graphite'), accent: '#475569', menuBg: '#1f2937', menuFg: '#e5e7eb' },
        { name: tr('Sáng', 'Light'), accent: '#1d5fd1', menuBg: '#ffffff', menuFg: '#334155' }
    ];
    const FONTS = {
        segoe: '"Segoe UI", Roboto, Arial, sans-serif',
        arial: 'Arial, Helvetica, sans-serif',
        tahoma: 'Tahoma, Verdana, sans-serif',
        times: '"Times New Roman", Times, serif'
    };
    const COLORS = ['accent', 'menuBg', 'menuFg', 'pageBg', 'text'];
    // Chế độ tối: nền trang và chữ nội dung lấy theo bộ này, màu menu và màu chủ đạo giữ nguyên
    const DARK = { pageBg: '#151a21', text: '#dee2e6' };
    const prefersDark = window.matchMedia('(prefers-color-scheme: dark)');
    let printing = false;

    // Chỉ nhận giá trị hợp lệ: dữ liệu localStorage có thể cũ hoặc bị sửa tay
    function sanitize(raw) {
        const s = Object.assign({}, DEFAULTS, { closed: [] });
        if (!raw || typeof raw !== 'object') return s;
        if (['left', 'right', 'top', 'bottom'].includes(raw.pos)) s.pos = raw.pos;
        if (['light', 'dark', 'auto'].includes(raw.theme)) s.theme = raw.theme;
        ['hidden', 'mini', 'accordion'].forEach(k => s[k] = raw[k] === true);
        COLORS.forEach(k => { if (/^#[0-9a-f]{6}$/i.test(raw[k])) s[k] = raw[k]; });
        if (['13', '14', '15', '16', '18'].includes(raw.fontSize)) s.fontSize = raw.fontSize;
        if (Object.prototype.hasOwnProperty.call(FONTS, raw.font)) s.font = raw.font;
        if (Array.isArray(raw.closed)) s.closed = raw.closed.filter(x => typeof x === 'string');
        return s;
    }
    function load() {
        try { return sanitize(JSON.parse(localStorage.getItem(KEY))); } catch (e) { return sanitize(null); }
    }
    function save() {
        try { localStorage.setItem(KEY, JSON.stringify(state)); } catch (e) { /* trình duyệt chặn lưu trữ: chỉ áp dụng cho trang hiện tại */ }
    }

    const rgb = hex => [1, 3, 5].map(i => parseInt(hex.substr(i, 2), 16));
    const lighten = (hex, ratio) => '#' + rgb(hex).map(v => Math.round(v + (255 - v) * ratio).toString(16).padStart(2, '0')).join('');
    const darken = (hex, ratio) => '#' + rgb(hex).map(v => Math.round(v * (1 - ratio)).toString(16).padStart(2, '0')).join('');
    // Chữ trên nền màu chủ đạo: chọn đen hoặc trắng theo độ sáng của nền
    const contrast = hex => { const [r, g, b] = rgb(hex); return (r * 299 + g * 587 + b * 114) / 1000 > 155 ? '#111827' : '#ffffff'; };

    let state = load();

    // Màn hình hẹp: menu luôn là ngăn kéo bên trái / phải, không thu gọn, không ẩn cố định
    const effectivePos = () => narrow.matches && state.pos !== 'right' ? 'left' : state.pos;
    const isSide = () => effectivePos() === 'left' || effectivePos() === 'right';
    const isMini = () => !narrow.matches && isSide() && state.mini;
    // Nhóm hiển thị dạng bung nổi (menu ngang hoặc thu gọn) thay vì xổ tại chỗ
    const isPopup = () => !narrow.matches && (!isSide() || state.mini);

    // Khi in luôn dùng nền sáng
    const isDark = () => !printing && (state.theme === 'dark' || (state.theme === 'auto' && prefersDark.matches));

    function apply() {
        const set = (k, v) => root.style.setProperty(k, v);
        const dark = isDark();
        // Nền tối: liên kết dùng sắc sáng hơn của màu chủ đạo để đọc được
        const link = dark ? lighten(state.accent, .5) : darken(state.accent, .2);
        root.setAttribute('data-bs-theme', dark ? 'dark' : 'light');
        set('--accent', state.accent);
        set('--accent-dark', link);
        set('--accent-rgb', rgb(state.accent).join(', '));
        set('--accent-dark-rgb', rgb(link).join(', '));
        set('--accent-contrast', contrast(state.accent));
        set('--sidebar-bg', state.menuBg);
        set('--sidebar-fg', state.menuFg);
        set('--bg', dark ? DARK.pageBg : state.pageBg);
        set('--ui-text', dark ? DARK.text : state.text);
        set('--ui-font', FONTS[state.font]);
        root.style.fontSize = state.fontSize + 'px';
        root.setAttribute('data-menu-pos', effectivePos());
        root.toggleAttribute('data-menu-mini', isMini());
        root.toggleAttribute('data-menu-hidden', !narrow.matches && state.hidden);
    }
    apply();
    prefersDark.addEventListener('change', () => { if (state.theme === 'auto') apply(); });
    window.addEventListener('beforeprint', () => { printing = true; apply(); });
    window.addEventListener('afterprint', () => { printing = false; apply(); });

    document.addEventListener('DOMContentLoaded', function () {
        const sidebar = document.getElementById('sidebar');
        if (!sidebar) return;
        const groups = Array.from(sidebar.querySelectorAll('.menu-group'));
        const hasActive = g => !!g.querySelector('.menu-items a.active');
        // Xóa cả vị trí top do placeFlyout gán, nếu không nó làm lệch bảng bung khi đổi sang menu ngang
        const closePopups = () => groups.forEach(g => { g.classList.remove('pop'); g.querySelector('.menu-items').style.top = ''; });
        const closeDrawer = () => root.removeAttribute('data-menu-open');

        function syncGroups() {
            groups.forEach(g => {
                const collapsed = state.closed.includes(g.dataset.group);
                g.classList.toggle('collapsed', collapsed);
                g.classList.toggle('has-active', hasActive(g));
                g.querySelector('.menu-group-toggle').setAttribute('aria-expanded', String(isPopup() ? g.classList.contains('pop') : !collapsed));
            });
        }
        function syncControls() {
            document.querySelectorAll('[data-ui]').forEach(el => {
                const key = el.dataset.ui;
                if (el.type === 'radio') el.checked = state[key] === el.value;
                else if (el.type === 'checkbox') el.checked = state[key];
                else el.value = state[key];
            });
            document.getElementById('ui-mini').disabled = !isSide();
            document.querySelectorAll('[data-ui-action="menu-mini"]').forEach(b => {
                b.setAttribute('aria-pressed', String(isMini()));
                b.title = isMini() ? tr('Mở rộng menu (Alt+Shift+M)', 'Expand menu (Alt+Shift+M)') : tr('Thu gọn menu (Alt+Shift+M)', 'Collapse menu (Alt+Shift+M)');
            });
            document.querySelectorAll('.ui-preset').forEach(b => {
                const p = PRESETS[b.dataset.preset];
                b.classList.toggle('active', ['accent', 'menuBg', 'menuFg'].every(k => p[k] === state[k].toLowerCase()));
            });
        }
        function refresh() { apply(); syncGroups(); syncControls(); }
        function commit() { save(); refresh(); }

        // Nhóm chứa trang đang xem luôn được mở khi tải trang
        groups.filter(hasActive).forEach(g => state.closed = state.closed.filter(x => x !== g.dataset.group));
        if (state.accordion) {
            const current = groups.find(hasActive);
            if (current) state.closed = groups.filter(g => g !== current).map(g => g.dataset.group);
        }

        function toggleGroup(group) {
            const id = group.dataset.group;
            if (isPopup()) {
                const open = !group.classList.contains('pop');
                closePopups();
                group.classList.toggle('pop', open);
                if (open && isMini()) placeFlyout(group);
                syncGroups();
                return;
            }
            const opening = state.closed.includes(id);
            if (opening && state.accordion) state.closed = groups.map(g => g.dataset.group);
            state.closed = state.closed.filter(x => x !== id);
            if (!opening) state.closed.push(id);
            commit();
        }
        // Menu thu gọn: bảng bung dùng position:fixed nên phải tự canh theo chiều dọc
        function placeFlyout(group) {
            const panel = group.querySelector('.menu-items');
            const top = group.getBoundingClientRect().top;
            panel.style.top = Math.max(8, Math.min(top, window.innerHeight - panel.offsetHeight - 8)) + 'px';
        }

        const presetBox = document.getElementById('uiPresets');
        PRESETS.forEach((p, i) => {
            const b = document.createElement('button');
            b.type = 'button';
            b.className = 'ui-preset';
            b.dataset.preset = i;
            const swatch = document.createElement('i');
            swatch.style.background = 'linear-gradient(135deg, ' + p.menuBg + ' 50%, ' + p.accent + ' 50%)';
            b.append(swatch, p.name);
            presetBox.appendChild(b);
        });

        document.addEventListener('click', e => {
            const toggle = e.target.closest('.menu-group-toggle');
            if (toggle) { toggleGroup(toggle.closest('.menu-group')); return; }
            if (!e.target.closest('.menu-items')) { closePopups(); syncGroups(); }

            const preset = e.target.closest('.ui-preset');
            if (preset) {
                const p = PRESETS[preset.dataset.preset];
                Object.assign(state, { accent: p.accent, menuBg: p.menuBg, menuFg: p.menuFg });
                commit(); return;
            }
            const action = e.target.closest('[data-ui-action]')?.dataset.uiAction;
            if (!action) return;
            if (action === 'menu-toggle') {
                if (narrow.matches) { root.toggleAttribute('data-menu-open'); return; }
                state.hidden = !state.hidden;
            }
            else if (action === 'menu-close') { closeDrawer(); return; }
            else if (action === 'menu-mini') state.mini = !state.mini;
            else if (action === 'expand-all') { state.closed = []; state.accordion = false; }
            else if (action === 'collapse-all') state.closed = groups.map(g => g.dataset.group);
            else if (action === 'reset') state = sanitize(null);
            closePopups();
            commit();
        });

        function onControl(e) {
            const el = e.target.closest('[data-ui]');
            if (!el) return;
            const key = el.dataset.ui;
            state[key] = el.type === 'checkbox' ? el.checked : el.value;
            if (key === 'accordion' && state.accordion) {
                const keep = groups.find(hasActive) || groups.find(g => !state.closed.includes(g.dataset.group));
                state.closed = groups.filter(g => g !== keep).map(g => g.dataset.group);
            }
            closePopups();
            commit();
        }
        document.addEventListener('change', onControl);
        // Bảng chọn màu: cập nhật ngay khi đang kéo
        document.addEventListener('input', e => { if (e.target.matches('input[type=color][data-ui]')) onControl(e); });

        document.addEventListener('keydown', e => {
            if (e.key === 'Escape') { closePopups(); closeDrawer(); syncGroups(); }
            else if (e.ctrlKey && !e.altKey && !e.shiftKey && e.key.toLowerCase() === 'b') {
                e.preventDefault();
                sidebar.parentElement.querySelector('[data-ui-action="menu-toggle"]').click();
            }
            // Alt+Shift+M thu gọn / mở rộng menu, Alt+Shift+E mở hết nhóm, Alt+Shift+C đóng hết nhóm.
            // Dùng e.code để không phụ thuộc kiểu bàn phím / bộ gõ tiếng Việt.
            else if (e.altKey && e.shiftKey && !e.ctrlKey && !e.metaKey) {
                const action = { KeyM: 'menu-mini', KeyE: 'expand-all', KeyC: 'collapse-all' }[e.code];
                if (!action) return;
                e.preventDefault();
                if (action === 'menu-mini') state.mini = !state.mini;
                else if (action === 'expand-all') { state.closed = []; state.accordion = false; }
                else state.closed = groups.map(g => g.dataset.group);
                closePopups();
                commit();
            }
        });
        sidebar.addEventListener('scroll', () => { if (isMini()) { closePopups(); syncGroups(); } });
        narrow.addEventListener('change', () => { closePopups(); closeDrawer(); refresh(); });
        // Đổi cấu hình ở tab khác thì tab này cập nhật theo
        window.addEventListener('storage', e => { if (e.key === KEY) { state = load(); refresh(); } });

        refresh();
    });
})();

// Cài đặt giao diện lưu theo người dùng ở máy chủ, và mục "Yêu thích" trên menu.
(function () {
    'use strict';
    const data = JSON.parse(document.getElementById('userPrefs')?.textContent || '{}');
    const pending = {};
    const tr = (vi, en) => document.documentElement.lang === 'en' ? en : vi;

    function send(key) {
        clearTimeout(pending[key]);
        delete pending[key];
        const token = document.querySelector('input[name=__RequestVerificationToken]')?.value;
        return fetch('/Preferences/Save', {
            method: 'POST', keepalive: true,
            headers: { RequestVerificationToken: token },
            body: new URLSearchParams({ key, value: JSON.stringify(data[key]) })
        });
    }
    window.HisPrefs = {
        get: key => data[key],
        // Gom các thay đổi liên tiếp (kéo độ rộng cột) thành một lần gửi
        set(key, value) {
            data[key] = value;
            clearTimeout(pending[key]);
            pending[key] = setTimeout(() => send(key), 400);
        },
        save(key, value) { data[key] = value; return send(key); }
    };
    window.addEventListener('pagehide', () => Object.keys(pending).forEach(send));

    // ----- Yêu thích -----
    // Chạy ngay (trước DOMContentLoaded) để ui-settings.js nhận nhóm này như các nhóm menu khác
    const menu = document.querySelector('.menu');
    if (!menu) return;
    const links = Array.from(menu.querySelectorAll('.menu-items a, a.menu-home'));
    let favorites = Array.isArray(data.favorites) ? data.favorites : [];
    const label = a => (a.querySelector('.menu-label') || a).textContent.replace(/[★☆]/g, '').trim();

    const title = tr('Yêu thích', 'Favourites');
    const group = document.createElement('div');
    group.className = 'menu-group';
    group.dataset.group = 'favorites';
    group.innerHTML = '<button type="button" class="menu-group-toggle"><svg class="menu-ico"><use href="#i-star" /></svg><span class="menu-label"></span><span class="menu-caret"></span></button><div class="menu-items"><div class="menu-items-title"></div></div>';
    group.querySelector('button').title = title;
    group.querySelector('.menu-label').textContent = title;
    group.querySelector('.menu-items-title').textContent = title;
    menu.querySelector('.menu-home').after(group);
    const items = group.querySelector('.menu-items');

    function star(href) {
        const s = document.createElement('span');
        s.className = 'fav-star';
        s.setAttribute('role', 'button');
        s.tabIndex = 0;
        s.dataset.fav = href;
        return s;
    }
    links.forEach(a => a.appendChild(star(a.getAttribute('href'))));

    // Ngôi sao cạnh tiêu đề: trang đang xem có đúng là một mục menu hay không
    const here = links.find(a => a.pathname === location.pathname && (!a.search || location.search.includes(a.search.slice(1))));
    if (here) {
        const s = star(here.getAttribute('href'));
        s.classList.add('fav-title', 'no-print');
        document.querySelector('.page-title')?.after(s);
    }

    function render() {
        items.querySelectorAll('a').forEach(a => a.remove());
        favorites.forEach(href => {
            // Chỉ hiện mục người dùng còn quyền thấy trong menu
            const source = links.find(a => a.getAttribute('href') === href);
            if (!source) return;
            const a = document.createElement('a');
            a.href = href;
            if (source.target) a.target = source.target;
            if (source.classList.contains('active')) a.className = 'current';
            const text = document.createElement('span');
            text.className = 'menu-label';
            text.textContent = label(source);
            a.append(text, star(href));
            items.appendChild(a);
        });
        group.hidden = !items.querySelector('a');
        document.querySelectorAll('.fav-star').forEach(s => {
            const on = favorites.includes(s.dataset.fav);
            s.textContent = on ? '★' : '☆';
            s.classList.toggle('on', on);
            s.title = on ? tr('Bỏ khỏi Yêu thích', 'Remove from favourites') : tr('Thêm vào Yêu thích', 'Add to favourites');
            s.setAttribute('aria-label', s.title);
            s.setAttribute('aria-pressed', String(on));
        });
    }

    function toggle(e) {
        const s = e.target.closest('.fav-star');
        if (!s || (e.type === 'keydown' && e.key !== 'Enter' && e.key !== ' ')) return;
        e.preventDefault();
        e.stopPropagation();
        const href = s.dataset.fav;
        favorites = favorites.includes(href) ? favorites.filter(x => x !== href) : favorites.concat(href);
        window.HisPrefs.set('favorites', favorites);
        render();
    }
    document.addEventListener('click', toggle, true);
    document.addEventListener('keydown', toggle, true);
    render();
})();

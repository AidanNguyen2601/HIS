// Lưới dữ liệu cho <table data-grid="tên">: ẩn / hiện, đổi độ rộng, đổi vị trí cột và phân trang.
// data-grid-server="trang,tổng trang,tổng dòng": máy chủ đã phân trang, ở đây chỉ chọn cỡ trang.
(function () {
    'use strict';
    const prefs = window.HisPrefs;
    const tr = (vi, en) => document.documentElement.lang === 'en' ? en : vi;
    const SIZES = [10, 25, 50, 100];
    const DEFAULT_SIZE = 25;
    const MAX_SERVER_SIZE = 200;

    const el = (tag, className, text) => {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text != null) node.textContent = text;
        return node;
    };
    const button = (text, className, onClick) => {
        const b = el('button', className, text);
        b.type = 'button';
        b.addEventListener('click', onClick);
        return b;
    };

    function init(table) {
        const head = table.tHead;
        if (!head || head.rows.length !== 1 || table.querySelector('[rowspan]')) return;
        const headers = Array.from(head.rows[0].cells);
        const count = headers.length;
        if (headers.some(c => c.colSpan > 1)) return;

        const name = table.dataset.grid;
        const key = 'grid:' + name;
        const server = table.dataset.gridServer ? table.dataset.gridServer.split(',').map(Number) : null;
        const serverSize = Number(table.dataset.gridSize) || DEFAULT_SIZE;
        const titles = headers.map((th, i) => th.textContent.trim() || tr('Thao tác', 'Actions') + (i === count - 1 ? '' : ' ' + (i + 1)));

        // Phân loại dòng: dữ liệu, dòng gộp toàn bảng (thông báo trống), dòng tổng cộng gộp một phần
        const rows = [], dataRows = [], fullRows = [];
        const spans = [];
        rows.push({ cells: headers, node: head.rows[0] });
        Array.from(table.tBodies).concat(table.tFoot || []).forEach(body => Array.from(body.rows).forEach(node => {
            const cells = Array.from(node.cells);
            if (cells.length === 1 && cells[0].colSpan >= count && count > 1) { fullRows.push(cells[0]); return; }
            if (cells.reduce((sum, c) => sum + c.colSpan, 0) !== count) return;
            const partial = cells.some(c => c.colSpan > 1);
            const flat = [];
            cells.forEach(cell => {
                const width = cell.colSpan;
                const group = [];
                // Tách ô gộp thành từng cột để ẩn và đổi chỗ được; nội dung nằm ở cột cuối đang hiện
                for (let k = 1; k < width; k++) { const filler = el('td'); node.insertBefore(filler, cell); group.push({ node: filler, col: flat.push(filler) - 1 }); }
                cell.colSpan = 1;
                group.push({ node: cell, col: flat.push(cell) - 1 });
                if (width > 1) spans.push({ parts: group, holder: cell, className: cell.className });
            });
            rows.push({ cells: flat, node });
            // Dòng tổng (in đậm) và dòng ô gộp luôn hiện, không tính vào phân trang
            if (!partial && !node.classList.contains('fw-bold') && node.parentElement.tagName !== 'TFOOT') dataRows.push(node);
        }));

        const identity = () => headers.map((_, i) => i);
        let order, hidden, widths, size, page = 1, moved = false;
        const pageKey = 'his.grid.' + name + location.pathname + location.search;

        function load() {
            const saved = prefs.get(key) || {};
            // Số cột đã khác (giao diện được sửa) thì bỏ bố cục cũ, chỉ giữ cỡ trang
            const same = saved.n === count;
            order = same && Array.isArray(saved.order) && saved.order.length === count ? saved.order.slice() : identity();
            hidden = new Set(same && Array.isArray(saved.hidden) ? saved.hidden : []);
            widths = same && saved.widths ? Object.assign({}, saved.widths) : {};
            size = Number.isInteger(saved.size) && saved.size >= 0 ? saved.size : (server ? serverSize : DEFAULT_SIZE);
        }
        const state = () => ({ n: count, order, hidden: Array.from(hidden), widths, size });
        const save = () => prefs.set(key, state());

        const wrap = el('div', 'grid-scroll');
        table.before(wrap);
        wrap.appendChild(table);
        table.classList.add('grid-table');

        // ----- Cột -----
        function applyColumns() {
            const reorder = moved || order.some((c, i) => c !== i);
            rows.forEach(row => {
                if (reorder) order.forEach(c => row.node.appendChild(row.cells[c]));
                row.cells.forEach((cell, c) => cell.classList.toggle('grid-hide', hidden.has(c)));
            });
            moved = reorder;
            spans.forEach(span => {
                const visible = order.filter(c => span.parts.some(p => p.col === c) && !hidden.has(c));
                if (!visible.length) return;
                const target = span.parts.find(p => p.col === visible[visible.length - 1]).node;
                if (target === span.holder) return;
                while (span.holder.firstChild) target.appendChild(span.holder.firstChild);
                target.className = span.className;
                span.holder.className = '';
                span.holder = target;
            });
            fullRows.forEach(cell => cell.colSpan = count - hidden.size);
            applyWidths();
        }
        function applyWidths() {
            table.style.tableLayout = '';
            table.style.width = '';
            headers.forEach(th => th.style.width = '');
            const custom = Object.keys(widths).length > 0;
            wrap.classList.toggle('grid-wide', custom);
            if (!custom) return;
            // Cột chưa đặt độ rộng giữ độ rộng tự nhiên
            const shown = identity().filter(c => !hidden.has(c));
            const px = shown.map(c => widths[c] || headers[c].offsetWidth || 120);
            shown.forEach((c, i) => headers[c].style.width = px[i] + 'px');
            table.style.tableLayout = 'fixed';
            table.style.width = px.reduce((a, b) => a + b, 0) + 'px';
        }
        function move(column, before) {
            if (column === before) return;
            order.splice(order.indexOf(column), 1);
            order.splice(before == null ? order.length : order.indexOf(before), 0, column);
            moved = true;
            save(); applyColumns(); renderPanel();
        }

        // Kéo tiêu đề để đổi vị trí, kéo mép phải để đổi độ rộng
        let dragged = null;
        headers.forEach((th, c) => {
            th.draggable = true;
            th.addEventListener('dragstart', e => { dragged = c; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', String(c)); });
            th.addEventListener('dragover', e => { if (dragged != null) e.preventDefault(); });
            th.addEventListener('drop', e => {
                if (dragged == null) return;
                e.preventDefault();
                const after = order.indexOf(dragged) < order.indexOf(c);
                move(dragged, after ? order[order.indexOf(c) + 1] ?? null : c);
            });
            th.addEventListener('dragend', () => dragged = null);
            const handle = el('span', 'grid-resize no-print');
            handle.title = tr('Kéo để đổi độ rộng cột', 'Drag to resize the column');
            th.appendChild(handle);
            handle.addEventListener('pointerdown', e => {
                e.preventDefault();
                th.draggable = false;
                const startX = e.clientX, start = th.offsetWidth;
                headers.forEach((h, i) => { if (!hidden.has(i) && !widths[i]) widths[i] = h.offsetWidth; });
                const onMove = ev => { widths[c] = Math.max(40, Math.round(start + ev.clientX - startX)); applyWidths(); };
                const onUp = () => {
                    document.removeEventListener('pointermove', onMove);
                    document.removeEventListener('pointerup', onUp);
                    th.draggable = true;
                    save(); renderPanel();
                };
                document.addEventListener('pointermove', onMove);
                document.addEventListener('pointerup', onUp);
            });
        });

        // ----- Bảng chọn cột -----
        const bar = el('div', 'grid-bar no-print');
        const drop = el('div', 'dropdown');
        const toggle = el('button', 'btn btn-sm btn-outline-secondary', '☰ ' + tr('Cột', 'Columns'));
        toggle.type = 'button';
        toggle.dataset.bsToggle = 'dropdown';
        toggle.dataset.bsAutoClose = 'outside';
        const panel = el('div', 'dropdown-menu dropdown-menu-end grid-panel');
        drop.append(toggle, panel);
        bar.appendChild(drop);
        wrap.before(bar);

        function renderPanel() {
            panel.replaceChildren();
            order.forEach((c, position) => {
                const line = el('div', 'grid-col');
                const label = el('label');
                const check = el('input', 'form-check-input');
                check.type = 'checkbox';
                check.checked = !hidden.has(c);
                check.disabled = check.checked && hidden.size === count - 1;
                check.addEventListener('change', () => {
                    if (check.checked) hidden.delete(c); else hidden.add(c);
                    save(); applyColumns(); renderPanel();
                });
                label.append(check, el('span', null, titles[c]));
                const width = el('input', 'form-control form-control-sm');
                width.type = 'number';
                width.min = 40;
                width.max = 1000;
                width.placeholder = tr('tự động', 'auto');
                width.value = widths[c] || '';
                width.title = tr('Độ rộng (px)', 'Width (px)');
                width.setAttribute('aria-label', width.title + ' – ' + titles[c]);
                width.addEventListener('change', () => {
                    const v = parseInt(width.value, 10);
                    if (v > 0) widths[c] = Math.min(1000, Math.max(40, v)); else delete widths[c];
                    save(); applyWidths(); renderPanel();
                });
                const up = button('↑', 'btn btn-sm btn-link', () => move(c, order[position - 1]));
                up.disabled = position === 0;
                up.title = tr('Chuyển sang trái', 'Move left');
                const down = button('↓', 'btn btn-sm btn-link', () => move(c, order[position + 2] ?? null));
                down.disabled = position === count - 1;
                down.title = tr('Chuyển sang phải', 'Move right');
                line.append(label, width, up, down);
                panel.appendChild(line);
            });
            panel.appendChild(button(tr('Khôi phục mặc định', 'Restore default'), 'btn btn-sm btn-outline-secondary w-100 mt-2', () => {
                order = identity(); hidden.clear(); widths = {};
                save(); applyColumns(); renderPanel();
            }));
        }

        // ----- Phân trang -----
        const foot = el('div', 'grid-foot no-print');
        wrap.after(foot);

        function setSize(value) {
            size = value;
            page = 1;
            if (!server) { save(); renderPage(); return; }
            // Máy chủ cần cỡ trang mới trước khi tải lại
            const url = new URL(location.href);
            url.searchParams.delete('page');
            prefs.save(key, state()).then(() => location.assign(url));
        }

        function sizeControl() {
            const box = el('label', 'grid-size', tr('Hiển thị', 'Show'));
            const select = el('select', 'form-select form-select-sm');
            const values = SIZES.concat(server ? [] : [0]);
            // "Tất cả" (0) đứng cuối
            if (!values.includes(size)) values.push(size);
            values.sort((a, b) => (a || Infinity) - (b || Infinity));
            values.forEach(v => select.add(new Option(v === 0 ? tr('Tất cả', 'All') : v, v, false, v === size)));
            select.add(new Option(tr('Số khác…', 'Other…'), 'custom'));
            const custom = el('input', 'form-control form-control-sm d-none');
            custom.type = 'number';
            custom.min = 1;
            custom.max = server ? MAX_SERVER_SIZE : 10000;
            custom.placeholder = tr('Nhập số', 'Number');
            select.addEventListener('change', () => {
                if (select.value !== 'custom') { setSize(Number(select.value)); return; }
                custom.classList.remove('d-none');
                custom.focus();
            });
            custom.addEventListener('change', () => {
                const v = parseInt(custom.value, 10);
                if (v > 0) setSize(Math.min(v, Number(custom.max)));
            });
            box.append(select, custom, el('span', null, tr('dòng / trang', 'rows per page')));
            return box;
        }

        function renderPage() {
            foot.replaceChildren();
            if (server) {
                if (server[2] > SIZES[0] || server[1] > 1) foot.append(sizeControl(), el('span', 'text-muted', tr('Tổng ', 'Total ') + server[2]));
                return;
            }
            const total = dataRows.length;
            const per = size || total || 1;
            const pages = Math.max(1, Math.ceil(total / per));
            page = Math.min(Math.max(1, page), pages);
            const first = (page - 1) * per;
            dataRows.forEach((row, i) => row.classList.toggle('grid-off', i < first || i >= first + per));
            try { sessionStorage.setItem(pageKey, page); } catch { /* không lưu được thì thôi */ }
            if (total <= Math.min(SIZES[0], size || SIZES[0])) return;

            foot.append(sizeControl(), el('span', 'text-muted', (first + 1) + '–' + Math.min(first + per, total) + ' / ' + total));
            if (pages === 1) return;
            const list = el('ul', 'pagination pagination-sm mb-0 ms-auto');
            const item = (text, target, disabled, active) => {
                const li = el('li', 'page-item' + (disabled ? ' disabled' : '') + (active ? ' active' : ''));
                li.appendChild(button(text, 'page-link', () => { page = target; renderPage(); }));
                list.appendChild(li);
            };
            item('«', page - 1, page === 1);
            let previous = 0;
            for (let p = 1; p <= pages; p++) {
                if (p !== 1 && p !== pages && Math.abs(p - page) > 2) continue;
                if (p - previous > 1) item('…', p - 1, false);
                item(String(p), p, false, p === page);
                previous = p;
            }
            item('»', page + 1, page === pages);
            foot.appendChild(list);
        }

        load();
        // Trang tự tải lại (danh sách chờ) giữ nguyên trang đang xem
        page = Number(sessionStorage.getItem(pageKey)) || 1;
        applyColumns();
        renderPanel();
        renderPage();
    }

    document.querySelectorAll('table[data-grid]').forEach(init);
})();

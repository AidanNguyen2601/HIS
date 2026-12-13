// Lưới dữ liệu cho <table data-grid="tên">: ẩn / hiện, đổi độ rộng, đổi vị trí cột, sắp xếp, lọc theo cột,
// phân trang và xuất Excel.
// data-grid-server="trang,tổng trang,tổng dòng": máy chủ đã phân trang; sắp xếp và lọc (các cột trong
// data-grid-cols) cũng làm ở máy chủ qua tham số sort, dir, f0, f1… trên địa chỉ trang.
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

    const clean = text => text.replace(/\s+/g, ' ').trim();
    /** Chữ của một ô như người dùng đọc: bỏ nút bấm, ô chọn lấy mục đang chọn, ô nhập lấy giá trị */
    function cellText(cell) {
        if (!cell) return '';
        const copy = cell.cloneNode(true);
        copy.querySelectorAll('button, a.btn, script, .grid-resize, input[type=hidden], input[type=date], input[type=checkbox]').forEach(n => n.remove());
        copy.querySelectorAll('select').forEach(n => n.replaceWith(' ' + ((n.querySelector('option[selected]') || n.options[0])?.textContent || '') + ' '));
        copy.querySelectorAll('input, textarea').forEach(n => n.replaceWith(' ' + (n.getAttribute('value') || n.textContent || '') + ' '));
        copy.querySelectorAll('br, div, small').forEach(n => n.prepend(' '));
        return clean(copy.textContent);
    }
    const plain = text => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/gi, 'd').toLowerCase();
    /** Giá trị để sắp xếp: ngày dd/MM/yyyy, số kiểu 1.234,5 hoặc chữ */
    function sortValue(text) {
        const d = text.match(/^(\d{2})\/(\d{2})\/(\d{4})(?: (\d{2}):(\d{2}))?/);
        if (d) return Number(d[3] + d[2] + d[1] + (d[4] || '00') + (d[5] || '00'));
        const n = text.replace(/\s*(đ|%|ml)$/, '');
        if (/^-?(\d{1,3}(\.\d{3})+|\d+)(,\d+)?$/.test(n)) return Number(n.replace(/\./g, '').replace(',', '.'));
        return text;
    }
    function compare(a, b) {
        if (typeof a === 'number' && typeof b === 'number') return a - b;
        return String(a).localeCompare(String(b), 'vi', { numeric: true });
    }

    /** Các dòng của bảng, đã trải ô gộp ra đủ số cột (dùng cho bảng tải về để xuất) */
    function matrix(table, count) {
        const lines = [];
        Array.from(table.tBodies).concat(table.tFoot || []).forEach(body => Array.from(body.rows).forEach(node => {
            const cells = Array.from(node.cells);
            if (cells.length === 1 && cells[0].colSpan >= count && count > 1) return;
            const line = [];
            cells.forEach(cell => { for (let k = 1; k < cell.colSpan; k++) line.push(''); line.push(cellText(cell)); });
            if (line.length === count) lines.push(line);
        }));
        return lines;
    }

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

        // Dòng tổng cộng và dòng dữ liệu (đủ ô, đã trải ô gộp) để xuất và để báo khi lọc
        const totalRows = rows.slice(1).filter(r => !dataRows.includes(r.node));
        const cellsOf = new Map(rows.map(r => [r.node, r.cells]));
        const headTitles = headers.map(th => clean(th.textContent));
        const url = new URL(location.href);
        const serverCols = server ? new Set((table.dataset.gridCols || '').split(',').filter(Boolean).map(Number)) : null;
        // Chỉ sắp xếp tại chỗ được khi các dòng dữ liệu nằm liền nhau (không xen dòng tổng phụ, dòng chi tiết)
        const contiguous = dataRows.every((r, i) => i === 0 || dataRows[i - 1].nextElementSibling === r);
        const original = dataRows.slice();
        const afterRows = dataRows.length ? dataRows[dataRows.length - 1].nextSibling : null;
        const rowParent = dataRows.length ? dataRows[0].parentNode : null;
        const canSort = c => headTitles[c] !== '' && (server ? serverCols.has(c) : contiguous && dataRows.length > 1);
        const canFilter = c => headTitles[c] !== '' && (server ? serverCols.has(c) : dataRows.length > 1);

        const viewKey = 'his.gridview.' + name + location.pathname + location.search;
        let sort = null, filters = {}, matched = dataRows;
        if (server) {
            const current = (table.dataset.gridSort || '').split(',');
            if (current.length === 2) sort = { col: Number(current[0]), desc: current[1] === 'desc' };
            serverCols.forEach(c => { const v = url.searchParams.get('f' + c); if (v) filters[c] = v; });
        } else {
            try {
                const saved = JSON.parse(sessionStorage.getItem(viewKey)) || {};
                sort = saved.sort || null;
                filters = saved.filters || {};
            } catch { /* bỏ qua giá trị hỏng */ }
        }

        /** Mở lại trang với tham số mới (lưới phân trang tại máy chủ) */
        function go(change) {
            const next = new URL(location.href);
            next.searchParams.delete('page');
            next.searchParams.delete('all');
            next.searchParams.delete('print');
            change(next.searchParams);
            location.assign(next);
        }
        function remember() {
            try { sessionStorage.setItem(viewKey, JSON.stringify({ sort, filters })); } catch { /* không lưu được thì thôi */ }
        }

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

        // ----- Sắp xếp -----
        function markSort() {
            headers.forEach((th, c) => {
                const on = sort && sort.col === c;
                th.classList.toggle('grid-asc', !!on && !sort.desc);
                th.classList.toggle('grid-desc', !!on && sort.desc);
                if (on) th.setAttribute('aria-sort', sort.desc ? 'descending' : 'ascending'); else th.removeAttribute('aria-sort');
            });
        }
        /** Áp bộ lọc và thứ tự vào các dòng đang có trên trang (lưới phân trang tại chỗ) */
        function applyView() {
            if (server) return;
            let ordered = original;
            if (sort && canSort(sort.col)) {
                const keyed = original.map((node, i) => ({ node, i, v: sortValue(cellText(cellsOf.get(node)[sort.col])) }));
                // Ô trống luôn đứng cuối
                keyed.sort((a, b) => (a.v === '') - (b.v === '') || (sort.desc ? -1 : 1) * compare(a.v, b.v) || a.i - b.i);
                ordered = keyed.map(k => k.node);
            }
            if (rowParent && contiguous) ordered.forEach(node => rowParent.insertBefore(node, afterRows));
            const wanted = Object.entries(filters).map(([c, v]) => [Number(c), plain(v)]);
            matched = ordered.filter(node => wanted.every(([c, v]) => plain(cellText(cellsOf.get(node)[c])).includes(v)));
            const shown = new Set(matched);
            original.forEach(node => node.classList.toggle('grid-filtered', !shown.has(node)));
            note.classList.toggle('d-none', !(wanted.length && totalRows.length));
        }
        headers.forEach((th, c) => {
            if (!canSort(c)) return;
            th.classList.add('grid-sortable');
            th.addEventListener('click', e => {
                if (e.target.closest('.grid-resize')) return;
                // Bấm lần lượt: tăng dần → giảm dần → thứ tự ban đầu
                sort = !sort || sort.col !== c ? { col: c, desc: false } : !sort.desc ? { col: c, desc: true } : null;
                if (server) { go(q => { q.delete('sort'); q.delete('dir'); if (sort) { q.set('sort', c); if (sort.desc) q.set('dir', 'desc'); } }); return; }
                page = 1;
                remember(); markSort(); applyView(); renderPage();
            });
        });

        // ----- Lọc theo cột -----
        const note = el('span', 'text-muted small me-auto d-none', tr('Dòng tổng cộng tính trên toàn danh sách, không theo bộ lọc.', 'Totals cover the whole list, not the filtered rows.'));
        const filterable = headers.some((_, c) => canFilter(c));
        if (filterable) {
            const line = el('tr', 'grid-filter no-print');
            const inputs = headers.map((_, c) => {
                const td = el('th');
                if (canFilter(c)) {
                    const input = el('input', 'form-control form-control-sm');
                    input.type = 'search';
                    input.value = filters[c] || '';
                    input.setAttribute('aria-label', tr('Lọc cột ', 'Filter column ') + titles[c]);
                    const apply = () => {
                        const value = input.value.trim();
                        if (value) filters[c] = value; else delete filters[c];
                        page = 1;
                        remember(); applyView(); renderPage();
                    };
                    if (server) {
                        const submit = () => {
                            if (input.value.trim() === (url.searchParams.get('f' + c) || '')) return;
                            go(q => { if (input.value.trim()) q.set('f' + c, input.value.trim()); else q.delete('f' + c); });
                        };
                        input.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); submit(); } });
                        input.addEventListener('change', submit);
                    } else input.addEventListener('input', apply);
                    td.appendChild(input);
                }
                line.appendChild(td);
                return td;
            });
            head.appendChild(line);
            rows.push({ cells: inputs, node: line });
            line.classList.toggle('d-none', Object.keys(filters).length === 0);
            const toggleFilter = button(tr('Lọc', 'Filter'), 'btn btn-sm btn-outline-secondary grid-filter-toggle', () => {
                const hide = !line.classList.contains('d-none');
                line.classList.toggle('d-none', hide);
                if (!hide) { line.querySelector('input')?.focus(); return; }
                if (Object.keys(filters).length === 0) return;
                if (server) { go(q => serverCols.forEach(c => q.delete('f' + c))); return; }
                filters = {};
                line.querySelectorAll('input').forEach(i => i.value = '');
                page = 1;
                remember(); applyView(); renderPage();
            });
            bar.prepend(toggleFilter);
        }

        // ----- Xuất Excel -----
        async function exportRows() {
            let data;
            if (server) {
                // Tải lại đúng danh sách đang lọc / sắp xếp nhưng đủ mọi dòng
                const all = new URL(location.href);
                all.searchParams.set('all', '1');
                all.searchParams.delete('page');
                all.searchParams.delete('print');
                const response = await fetch(all);
                if (!response.ok) throw new Error(response.status);
                const full = new DOMParser().parseFromString(await response.text(), 'text/html').querySelector('table[data-grid="' + name + '"]');
                if (!full) throw new Error('grid');
                if (full.dataset.gridTruncated) alert(tr('Chỉ xuất ' + full.dataset.gridTruncated + ' dòng đầu. Hãy thu hẹp bộ lọc.',
                    'Only the first ' + full.dataset.gridTruncated + ' rows are exported. Narrow the filter.'));
                data = matrix(full, count);
            } else {
                const nodes = Object.keys(filters).length ? matched : matched.concat(totalRows.map(r => r.node));
                data = nodes.map(node => cellsOf.get(node).map(cellText));
            }
            // Theo thứ tự và cột đang hiện; bỏ cột thao tác (không tiêu đề, không có chữ)
            const columns = order.filter(c => !hidden.has(c) && (headTitles[c] !== '' || data.some(line => line[c] !== '')));
            const body = {
                head: columns.map(c => headTitles[c]),
                numeric: columns.map(c => headers[c].classList.contains('num')),
                rows: data.map(line => columns.map(c => line[c]))
            };
            const token = document.querySelector('input[name=__RequestVerificationToken]')?.value;
            const response = await fetch('/Export/Xlsx', {
                method: 'POST', headers: { RequestVerificationToken: token },
                body: new URLSearchParams({ grid: name, data: JSON.stringify(body) })
            });
            if (!response.ok || !(response.headers.get('content-type') || '').includes('spreadsheetml')) throw new Error(response.status);
            const link = el('a');
            link.href = URL.createObjectURL(await response.blob());
            link.download = name + '-' + new Date().toISOString().slice(0, 10) + '.xlsx';
            link.click();
            URL.revokeObjectURL(link.href);
        }
        // Máy chủ cũng từ chối nếu vai trò không được xuất; ở đây chỉ ẩn nút
        if (dataRows.length && document.body.dataset.export === '1') {
            const excel = button('⤓ Excel', 'btn btn-sm btn-outline-secondary grid-export', () => {
                excel.disabled = true;
                exportRows()
                    .catch(() => alert(tr('Không xuất được tệp Excel. Tải lại trang rồi thử lại.', 'The Excel file could not be created. Reload the page and try again.')))
                    .finally(() => excel.disabled = false);
            });
            bar.prepend(excel);
        }
        bar.prepend(note);

        // Nút in của trang: lưới máy chủ còn trang khác thì mở bản đủ dòng rồi mới in
        document.querySelectorAll('[data-grid-print="' + name + '"]').forEach(b => b.addEventListener('click', () => {
            if (server && url.searchParams.get('all') !== '1' && server[1] > 1) {
                go(q => { q.set('all', '1'); q.set('print', '1'); });
                return;
            }
            window.print();
        }));
        if (url.searchParams.get('print') === '1') window.addEventListener('load', () => {
            if (table.dataset.gridTruncated) alert(tr('Chỉ in ' + table.dataset.gridTruncated + ' dòng đầu.', 'Only the first ' + table.dataset.gridTruncated + ' rows are printed.'));
            window.print();
        });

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
                if (url.searchParams.get('all') === '1') { foot.append(el('span', 'text-muted', tr('Tổng ', 'Total ') + server[2])); return; }
                if (server[2] <= SIZES[0] && server[1] <= 1) return;
                foot.append(sizeControl(), el('span', 'text-muted', tr('Tổng ', 'Total ') + server[2]));
                if (server[1] > 1) foot.appendChild(pager(server[0], server[1], p => {
                    const next = new URL(location.href);
                    next.searchParams.set('page', p);
                    location.assign(next);
                }));
                return;
            }
            const total = matched.length;
            const per = size || total || 1;
            const pages = Math.max(1, Math.ceil(total / per));
            page = Math.min(Math.max(1, page), pages);
            const first = (page - 1) * per;
            matched.forEach((row, i) => row.classList.toggle('grid-off', i < first || i >= first + per));
            try { sessionStorage.setItem(pageKey, page); } catch { /* không lưu được thì thôi */ }
            if (total <= Math.min(SIZES[0], size || SIZES[0])) {
                if (total < dataRows.length) foot.append(el('span', 'text-muted', total + ' / ' + dataRows.length));
                return;
            }

            foot.append(sizeControl(), el('span', 'text-muted', (first + 1) + '–' + Math.min(first + per, total) + ' / ' + total));
            if (pages > 1) foot.appendChild(pager(page, pages, p => { page = p; renderPage(); }));
        }

        function pager(page, pages, open) {
            const list = el('ul', 'pagination pagination-sm mb-0 ms-auto');
            const item = (text, target, disabled, active) => {
                const li = el('li', 'page-item' + (disabled ? ' disabled' : '') + (active ? ' active' : ''));
                li.appendChild(button(text, 'page-link', () => open(target)));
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
            return list;
        }

        load();
        // Trang tự tải lại (danh sách chờ) giữ nguyên trang đang xem
        page = Number(sessionStorage.getItem(pageKey)) || 1;
        applyColumns();
        renderPanel();
        markSort();
        applyView();
        renderPage();
    }

    document.querySelectorAll('table[data-grid]').forEach(init);
})();

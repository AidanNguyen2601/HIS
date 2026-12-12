// Xác nhận trước thao tác quan trọng: <form data-confirm="...">
document.addEventListener('submit', function (e) {
    const msg = e.target.getAttribute('data-confirm');
    if (msg && !confirm(msg)) e.preventDefault();
});

// ===== Bảng nhiều dòng (đơn thuốc, phiếu nhập, chuyển kho) =====
// Nút data-add-row="idBảng": nhân bản dòng cuối; nút data-remove-row: xóa dòng (giữ tối thiểu 1 dòng)
document.addEventListener('click', function (e) {
    const add = e.target.closest('[data-add-row]');
    if (add) {
        const tbody = document.getElementById(add.getAttribute('data-add-row')).querySelector('tbody');
        const last = tbody.querySelector('tr:last-child');
        const row = last.cloneNode(true);
        row.querySelectorAll('input').forEach(i => i.value = '');
        row.querySelectorAll('select').forEach(s => s.selectedIndex = 0);
        tbody.appendChild(row);
        return;
    }
    const rm = e.target.closest('[data-remove-row]');
    if (rm) {
        const tr = rm.closest('tr'), tbody = tr.parentElement;
        if (tbody.children.length > 1) tr.remove();
        else tr.querySelectorAll('input,select').forEach(i => { if (i.tagName === 'SELECT') i.selectedIndex = 0; else i.value = ''; });
    }
});

// Trước khi gửi: đổi tên trường mỗi dòng thành lines[i].Ten để model binding nhận danh sách
function indexRows(form, prefix) {
    form.querySelectorAll('tbody tr').forEach((tr, i) => {
        tr.querySelectorAll('input[name],select[name]').forEach(el => {
            const base = el.name.replace(/^.*\./, '');
            el.name = prefix + '[' + i + '].' + base;
        });
    });
}
const rxForm = document.getElementById('rxForm');
if (rxForm) rxForm.addEventListener('submit', () => indexRows(rxForm, 'lines'));
document.querySelectorAll('form[data-lines]').forEach(f => f.addEventListener('submit', () => indexRows(f, f.getAttribute('data-lines'))));

// ===== Lọc danh sách dịch vụ =====
document.querySelectorAll('[data-filter-list]').forEach(function (inp) {
    const list = document.getElementById(inp.getAttribute('data-filter-list'));
    inp.addEventListener('input', () => {
        const k = inp.value.toLowerCase();
        list.querySelectorAll('.svc-item').forEach(el => el.style.display = !k || el.textContent.toLowerCase().includes(k) ? '' : 'none');
    });
});

// ===== Gợi ý ICD-10 =====
document.querySelectorAll('input[data-icd]').forEach(function (inp) {
    const list = document.getElementById(inp.getAttribute('list'));
    let timer;
    inp.addEventListener('input', () => {
        clearTimeout(timer);
        timer = setTimeout(async () => {
            const q = inp.value.trim();
            if (q.length < 1 || q.includes(' – ')) return;
            const res = await fetch('/Encounter/Icd?q=' + encodeURIComponent(q));
            if (!res.ok) return;
            const data = await res.json();
            list.innerHTML = '';
            data.forEach(x => { const o = document.createElement('option'); o.value = x.code + ' – ' + x.name; list.appendChild(o); });
        }, 200);
    });
});

// ===== Hình thức ra viện: hiện ô "chuyển đến" khi chuyển tuyến =====
document.querySelectorAll('select[data-discharge]').forEach(function (sel) {
    const box = sel.closest('form').querySelector('[data-transfer]');
    const sync = () => { if (box) box.style.display = sel.value.startsWith('Transfer') ? '' : 'none'; };
    sel.addEventListener('change', sync); sync();
});

// ===== Thu trước: cộng tiền các dòng được chọn =====
document.querySelectorAll('form[data-prepay]').forEach(function (form) {
    const out = form.querySelector('[data-prepay-total]');
    const recalc = () => {
        let t = 0;
        form.querySelectorAll('input[name=chargeIds]:checked').forEach(c => t += parseFloat(c.getAttribute('data-amount') || '0'));
        out.textContent = Math.round(t).toLocaleString('vi-VN');
    };
    form.addEventListener('change', recalc); recalc();
});

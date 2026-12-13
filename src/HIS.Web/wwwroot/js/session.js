// Phiên đăng nhập hết hạn khi máy chủ không nhận yêu cầu nào. Người đang gõ một biểu mẫu dài chưa gửi gì lên,
// nên khi có thao tác thì báo cho máy chủ biết (nhiều nhất 2 phút một lần). Không thao tác thì không gửi.
(() => {
    const gap = 2 * 60 * 1000;
    let last = Date.now();
    const touch = () => {
        if (Date.now() - last < gap) return;
        last = Date.now();
        fetch('/Account/Ping', { headers: { 'X-Requested-With': 'XMLHttpRequest' }, cache: 'no-store' }).catch(() => { });
    };
    ['keydown', 'pointerdown', 'input'].forEach(type => document.addEventListener(type, touch, { passive: true }));
})();

// Đặt lịch theo bác sĩ: phòng -> bác sĩ -> ngày -> khung giờ (xem Views/Shared/_SlotPicker.cshtml)
document.querySelectorAll('[data-slot-picker]').forEach(function (root) {
    const form = root.closest('form');
    const room = form.querySelector('[name=roomId]');
    const part = name => form.querySelector('[data-part=' + name + ']');
    const doctor = part('doctor').querySelector('select');
    const day = part('day').querySelector('select');
    const list = part('slots').querySelector('[data-list]');
    const time = form.querySelector('[name=scheduledAt]');
    const locale = document.documentElement.lang === 'en' ? 'en-GB' : 'vi-VN';
    const optional = root.dataset.optional === '1';
    let doctors = [];
    let request = 0; // bỏ qua câu trả lời của lựa chọn cũ

    const show = (el, on) => el.classList.toggle('d-none', !on);
    const get = url => fetch(url, { headers: { Accept: 'application/json' } }).then(r => r.ok ? r.json() : []).catch(() => []);
    const note = text => {
        const el = document.createElement('div');
        el.className = 'small text-muted';
        el.textContent = text;
        list.replaceChildren(el);
    };
    const byDoctor = () => doctor.value !== '';

    function mode() {
        const hasDoctors = doctors.length > 0;
        show(part('doctor'), hasDoctors);
        doctor.required = hasDoctors && !optional;
        // Bắt buộc chọn bác sĩ thì không cho nhập giờ tự do
        const free = !hasDoctors || (optional && !byDoctor());
        show(part('time'), free);
        time.required = free;
        show(part('day'), byDoctor());
        show(part('slots'), byDoctor());
    }

    async function loadSlots() {
        const mine = ++request;
        time.value = '';
        list.replaceChildren();
        if (!day.value) return note(root.dataset.noDays);
        const slots = await get('/Slots/Free?doctorId=' + doctor.value + '&roomId=' + room.value + '&date=' + day.value);
        if (mine !== request) return;
        if (!slots.length) return note(root.dataset.noSlots);
        list.replaceChildren(...slots.flatMap((s, i) => {
            const input = document.createElement('input');
            input.type = 'radio';
            input.className = 'btn-check';
            input.name = 'slot';
            input.id = 'slot' + i;
            input.disabled = s.left <= 0;
            input.addEventListener('change', () => time.value = day.value + 'T' + s.time);
            const label = document.createElement('label');
            label.className = 'btn btn-sm btn-outline-primary';
            label.htmlFor = input.id;
            label.textContent = s.time;
            return [input, label];
        }));
    }

    function chooseDoctor() {
        ++request;
        time.value = '';
        mode();
        if (!byDoctor()) return;
        const dates = doctors.find(d => String(d.id) === doctor.value).dates;
        day.replaceChildren(...dates.map(d => new Option(new Date(d + 'T00:00').toLocaleDateString(locale,
            { weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric' }), d)));
        loadSlots();
    }

    async function chooseRoom() {
        const mine = ++request;
        doctors = [];
        doctor.replaceChildren(new Option(root.dataset.none, ''));
        time.value = '';
        mode();
        if (!room.value) return;
        const found = await get('/Slots/Doctors?roomId=' + room.value + '&days=' + root.dataset.days);
        if (mine !== request) return;
        doctors = found;
        doctor.append(...doctors.map(d => new Option(d.name, d.id)));
        mode();
    }

    room.addEventListener('change', chooseRoom);
    doctor.addEventListener('change', chooseDoctor);
    day.addEventListener('change', loadSlots);
    form.addEventListener('submit', function (e) {
        if (byDoctor() && !time.value) {
            e.preventDefault();
            alert(root.dataset.pick);
        }
    });
    chooseRoom();
});

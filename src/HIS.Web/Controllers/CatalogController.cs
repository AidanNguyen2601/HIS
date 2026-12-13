using static HIS.Web.Infrastructure.Lang;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Danh mục dùng chung: khoa phòng, buồng, giường, dịch vụ kỹ thuật, thuốc, ICD-10, tương tác thuốc, nhà cung cấp</summary>
[Authorize(Roles = AppRoles.Managers + "," + AppRoles.Pharmacist)]
public class CatalogController : Controller
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    public CatalogController(HisDbContext db, AuditService audit) { _db = db; _audit = audit; }

    private async Task<bool> SaveAsync<T>(T entity, int id, string kind, string name) where T : class
    {
        if (!ModelState.IsValid) return false;
        try
        {
            if (id == 0) _db.Add(entity); else _db.Update(entity);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(id == 0 ? "Thêm danh mục" : "Sửa danh mục", typeof(T).Name, id == 0 ? null : id, null, $"{kind} {name}");
            TempData["Success"] = L("Đã lưu {0}.", $"{L(kind)} {name}");
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            this.Rollback(_db);
            ModelState.AddModelError(string.Empty, L("Mã đã tồn tại trong danh mục."));
            return false;
        }
    }

    private async Task DeptListAsync(Func<Department, bool>? filter = null) =>
        ViewBag.Departments = (await _db.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync())
            .Where(filter ?? (_ => true)).Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToList();

    // ------------------------------------------------ Khoa / phòng
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Departments() => View(await _db.Departments.OrderBy(d => d.Code).ToListAsync());

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> EditDepartment(int id) => View(id == 0 ? new Department() : await _db.Departments.FindAsync(id));

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> EditDepartment(int id, Department m)
    {
        m.Id = id;
        return await SaveAsync(m, id, "khoa", m.Name) ? RedirectToAction(nameof(Departments)) : View(m);
    }

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Rooms() => View(await _db.Rooms.Include(r => r.Department).OrderBy(r => r.Code).ToListAsync());

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> EditRoom(int id) { await DeptListAsync(); return View(id == 0 ? new Room() : await _db.Rooms.FindAsync(id)); }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> EditRoom(int id, Room m)
    {
        m.Id = id;
        if (await SaveAsync(m, id, "phòng", m.Name)) return RedirectToAction(nameof(Rooms));
        await DeptListAsync(); return View(m);
    }

    // ------------------------------------------------ Chuyên khoa và ảnh bác sĩ
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Specialties()
    {
        ViewBag.Services = await _db.Services.Where(s => s.Group == ServiceGroup.Exam && s.IsActive).OrderBy(s => s.Name).ToListAsync();
        ViewBag.Doctors = await _db.Users.Where(u => u.Role == AppRoles.Doctor && u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        ViewBag.Profiles = await _db.DoctorProfiles.AsNoTracking()
            .Select(p => new DoctorProfile { Id = p.Id, SpecialtyId = p.SpecialtyId, PhotoVersion = p.PhotoVersion, PhotoType = p.PhotoType }).ToDictionaryAsync(p => p.Id);
        return View(await _db.Specialties.OrderBy(s => s.Name).ToListAsync());
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> SaveSpecialty(int id, string? name, int serviceItemId, bool isActive)
    {
        name = name?.Trim() ?? "";
        if (name.Length is < 2 or > 150) throw new BusinessException(L("Nhập tên chuyên khoa."));
        if (!await _db.Services.AnyAsync(s => s.Id == serviceItemId && s.Group == ServiceGroup.Exam && s.IsActive)) throw new BusinessException(L("Chọn dịch vụ khám."));
        var specialty = id == 0 ? _db.Specialties.Add(new Specialty()).Entity : await _db.Specialties.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy chuyên khoa."));
        specialty.Name = name; specialty.ServiceItemId = serviceItemId; specialty.IsActive = isActive;
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã lưu {0}.", name);
        return RedirectToAction(nameof(Specialties));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost, RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> SaveDoctor(int doctorId, int? specialtyId, IFormFile? photo)
    {
        var doctor = await _db.Users.FirstOrDefaultAsync(u => u.Id == doctorId && u.Role == AppRoles.Doctor) ?? throw new BusinessException(L("Chọn bác sĩ."));
        var profile = await _db.DoctorProfiles.FindAsync(doctorId) ?? _db.DoctorProfiles.Add(new DoctorProfile { Id = doctorId }).Entity;
        profile.SpecialtyId = specialtyId;
        if (photo is { Length: > 0 })
        {
            if (photo.Length > 2_000_000) throw new BusinessException(L("Ảnh tối đa 2 MB."));
            using var buffer = new MemoryStream();
            await photo.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            // Nhận loại theo nội dung tệp, không tin tên tệp hay loại trình duyệt gửi
            profile.PhotoType = bytes is [0xFF, 0xD8, 0xFF, ..] ? "image/jpeg" : bytes is [0x89, 0x50, 0x4E, 0x47, ..] ? "image/png"
                : throw new BusinessException(L("Ảnh phải là tệp JPG hoặc PNG."));
            profile.Photo = bytes;
            profile.PhotoVersion++;
        }
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã lưu {0}.", doctor.FullName);
        return RedirectToAction(nameof(Specialties));
    }

    // ------------------------------------------------ Lịch khám của bác sĩ
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Schedules()
    {
        ViewBag.Doctors = await _db.Users.Where(u => u.Role == AppRoles.Doctor && u.IsActive).OrderBy(u => u.FullName).ToListAsync();
        ViewBag.Rooms = await _db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).ToListAsync();
        var list = await _db.DoctorSchedules.Include(s => s.Doctor).Include(s => s.Room).ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        ViewBag.DaysOff = await _db.DaysOff.Include(o => o.Doctor).Where(o => o.ToDate >= today).OrderBy(o => o.FromDate).ToListAsync();
        // Thứ Hai đứng đầu tuần, Chủ nhật cuối
        return View(list.OrderBy(s => s.Doctor!.FullName).ThenBy(s => ((int)s.Weekday + 6) % 7).ThenBy(s => s.StartTime).ToList());
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> AddSchedule(int doctorId, int roomId, List<DayOfWeek> weekdays, TimeOnly start, TimeOnly end,
        [FromServices] AppointmentService appointments)
    {
        if (weekdays.Count == 0) throw new BusinessException(L("Chọn thứ trong tuần."));
        foreach (var day in weekdays.Distinct()) await appointments.AddScheduleAsync(doctorId, roomId, day, start, end);
        TempData["Success"] = L("Đã thêm lịch khám.");
        return RedirectToAction(nameof(Schedules));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> DeleteSchedule(int id)
    {
        var s = await _db.DoctorSchedules.FindAsync(id);
        if (s != null) { _db.DoctorSchedules.Remove(s); await _db.SaveChangesAsync(); }
        TempData["Success"] = L("Đã xóa ca khám.");
        return RedirectToAction(nameof(Schedules));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> AddDayOff(int? doctorId, DateOnly from, DateOnly to, string? reason, [FromServices] AppointmentService appointments)
    {
        var affected = await appointments.AddDayOffAsync(doctorId, from, to, reason);
        TempData["Success"] = affected == 0 ? L("Đã thêm ngày nghỉ.")
            : L("Đã thêm ngày nghỉ. Có {0} lịch hẹn đã đặt trong thời gian này, cần liên hệ người bệnh.", affected);
        return RedirectToAction(nameof(Schedules));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> DeleteDayOff(int id)
    {
        var o = await _db.DaysOff.FindAsync(id);
        if (o != null) { _db.DaysOff.Remove(o); await _db.SaveChangesAsync(); }
        TempData["Success"] = L("Đã xóa ngày nghỉ.");
        return RedirectToAction(nameof(Schedules));
    }

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Beds() => View(await _db.Beds.Include(b => b.Room).ThenInclude(r => r!.Department).Include(b => b.ServiceItem).OrderBy(b => b.Code).ToListAsync());

    private async Task BedListsAsync()
    {
        ViewBag.Wards = (await _db.Rooms.Include(r => r.Department).Where(r => r.Type == RoomType.Ward && r.IsActive).OrderBy(r => r.Code).ToListAsync())
            .Select(r => new SelectListItem($"{r.Name} – {r.Department!.Name}", r.Id.ToString())).ToList();
        ViewBag.BedServices = (await _db.Services.Where(s => s.Group == ServiceGroup.BedDay && s.IsActive).OrderBy(s => s.Name).ToListAsync())
            .Select(s => new SelectListItem($"{s.Name} – {s.BhytPrice.ToMoney()}", s.Id.ToString())).ToList();
    }

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> EditBed(int id) { await BedListsAsync(); return View(id == 0 ? new Bed() : await _db.Beds.FindAsync(id)); }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> EditBed(int id, Bed m)
    {
        m.Id = id;
        if (await SaveAsync(m, id, "giường", m.Code)) return RedirectToAction(nameof(Beds));
        await BedListsAsync(); return View(m);
    }

    // ------------------------------------------------ Dịch vụ kỹ thuật
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Services(ServiceGroup? group, string? q)
    {
        var query = _db.Services.Include(s => s.Department).Include(s => s.Parameters).AsQueryable();
        if (group.HasValue) query = query.Where(s => s.Group == group);
        if (!string.IsNullOrWhiteSpace(q)) { var p = Search.Pattern(q); query = query.Where(s => EF.Functions.ILike(s.Name, p) || EF.Functions.ILike(s.Code, p)); }
        ViewBag.Group = group; ViewBag.Q = q;
        return View(await query.OrderBy(s => s.Group).ThenBy(s => s.Name).ToListAsync());
    }

    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> EditService(int id)
    {
        await DeptListAsync();
        return View(id == 0 ? new ServiceItem() : await _db.Services.Include(s => s.Parameters.OrderBy(p => p.SortOrder)).FirstOrDefaultAsync(s => s.Id == id));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> EditService(int id, ServiceItem m)
    {
        m.Id = id; m.Parameters = new();
        ModelState.Remove(nameof(ServiceItem.Parameters));
        if (await SaveAsync(m, id, "dịch vụ", m.Name)) return RedirectToAction(nameof(EditService), new { id = m.Id });
        await DeptListAsync(); return View(m);
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> AddParameter(int serviceId, string code, string name, string? unit, decimal? refLow, decimal? refHigh, string? refText)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new BusinessException(L("Nhập mã và tên chỉ số."));
        var order = (await _db.LabParameters.Where(p => p.ServiceItemId == serviceId).Select(p => p.SortOrder).ToListAsync()).DefaultIfEmpty(0).Max() + 1;
        _db.LabParameters.Add(new LabParameter { ServiceItemId = serviceId, Code = code.Trim().ToUpper(), Name = name.Trim(), Unit = unit, RefLow = refLow, RefHigh = refHigh, RefText = refText, SortOrder = order });
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(EditService), new { id = serviceId });
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> DeleteParameter(int id)
    {
        var p = await _db.LabParameters.FindAsync(id) ?? throw new BusinessException(L("Không tìm thấy chỉ số."));
        if (await _db.LabResults.AnyAsync(r => r.LabParameterId == id)) throw new BusinessException(L("Chỉ số đã có kết quả xét nghiệm – không xóa được."));
        _db.LabParameters.Remove(p);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(EditService), new { id = p.ServiceItemId });
    }

    // ------------------------------------------------ Thuốc
    public async Task<IActionResult> Drugs(string? q)
    {
        var query = _db.Drugs.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var p = Search.Pattern(q); query = query.Where(d => EF.Functions.ILike(d.Name, p) || EF.Functions.ILike(d.ActiveIngredient, p) || EF.Functions.ILike(d.Code, p)); }
        ViewBag.Q = q;
        return View(await query.OrderBy(d => d.Name).ToListAsync());
    }

    public async Task<IActionResult> EditDrug(int id) => View(id == 0 ? new Drug() : await _db.Drugs.FindAsync(id));

    [HttpPost]
    public async Task<IActionResult> EditDrug(int id, Drug m)
    {
        m.Id = id;
        // Vật tư y tế không có đường dùng; với thuốc thì vẫn bắt buộc (XML BHYT cần DUONG_DUNG)
        if (m.IsSupply) { ModelState.Remove(nameof(Drug.Route)); m.Route ??= ""; }
        return await SaveAsync(m, id, "thuốc", m.Name) ? RedirectToAction(nameof(Drugs)) : View(m);
    }

    public async Task<IActionResult> Interactions() => View(await _db.DrugInteractions.OrderBy(i => i.IngredientA).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> AddInteraction(string ingredientA, string ingredientB, InteractionSeverity severity, string? description)
    {
        if (string.IsNullOrWhiteSpace(ingredientA) || string.IsNullOrWhiteSpace(ingredientB)) throw new BusinessException(L("Nhập đủ hai hoạt chất."));
        _db.DrugInteractions.Add(new DrugInteraction { IngredientA = ingredientA.Trim(), IngredientB = ingredientB.Trim(), Severity = severity, Description = description ?? "" });
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã thêm cặp tương tác.");
        return RedirectToAction(nameof(Interactions));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteInteraction(int id)
    {
        var x = await _db.DrugInteractions.FindAsync(id);
        if (x != null) { _db.DrugInteractions.Remove(x); await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Interactions));
    }

    public async Task<IActionResult> Suppliers() => View(await _db.Suppliers.OrderBy(s => s.Code).ToListAsync());
    public async Task<IActionResult> EditSupplier(int id) => View(id == 0 ? new Supplier() : await _db.Suppliers.FindAsync(id));

    [HttpPost]
    public async Task<IActionResult> EditSupplier(int id, Supplier m)
    {
        m.Id = id;
        return await SaveAsync(m, id, "nhà cung cấp", m.Name) ? RedirectToAction(nameof(Suppliers)) : View(m);
    }

    // ------------------------------------------------ ICD-10
    [Authorize(Roles = AppRoles.Managers)]
    public async Task<IActionResult> Icd(string? q)
    {
        var query = _db.Icds.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var p = Search.Pattern(q); query = query.Where(i => EF.Functions.ILike(i.Code, p) || EF.Functions.ILike(i.Name, p)); }
        ViewBag.Q = q;
        return View(await Grids.Icd.ApplyAsync(query, HttpContext, 50, x => x.OrderBy(i => i.Code)));
    }

    [Authorize(Roles = AppRoles.Managers), HttpPost]
    public async Task<IActionResult> AddIcd(string code, string name, string? chapter)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new BusinessException(L("Nhập mã và tên bệnh."));
        var c = code.Trim().ToUpper();
        if (await _db.Icds.AnyAsync(i => i.Code == c)) throw new BusinessException(L("Mã {0} đã có.", c));
        _db.Icds.Add(new Icd10 { Code = c, Name = name.Trim(), Chapter = chapter });
        await _db.SaveChangesAsync();
        TempData["Success"] = L("Đã thêm mã {0}.", c);
        return RedirectToAction(nameof(Icd), new { q = c });
    }
}

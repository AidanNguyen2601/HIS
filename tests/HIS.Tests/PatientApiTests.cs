using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HIS.Tests;

public class PatientAppWebApp : WebApp
{
    protected override bool Demo => true;
    protected override IEnumerable<(string Key, string Value)> Settings => new[]
    {
        ("His:PortalEnabled", "true"), ("His:OnlineBookingEnabled", "true"), ("His:KioskEnabled", "true"),
        ("His:BankBin", "970436"), ("His:BankAccountNo", "0123456789"), ("His:BankAccountName", "BENH VIEN DEMO"),
    };

    /// <summary>Client của ứng dụng di động: không cookie, gửi token trong tiêu đề</summary>
    public HttpClient ApiClient(string? token = null)
    {
        var http = CreateClient();
        if (token != null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return http;
    }

    public async Task<string> IssueCodeAsync(int patientId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PortalService>().IssueCodeAsync(patientId);
    }
}

/// <summary>API của ứng dụng di động: đăng nhập, chỉ thấy dữ liệu của chính mình, đặt lịch</summary>
public class PatientApiTests : IClassFixture<PatientAppWebApp>
{
    private const string Password = "BenhNhan@2026";
    private readonly PatientAppWebApp _app;
    public PatientApiTests(PatientAppWebApp app) => _app = app;

    private static async Task<JsonNode> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{response.RequestMessage!.RequestUri!.PathAndQuery}: {(int)response.StatusCode} {body}");
        return JsonNode.Parse(body)!;
    }

    /// <summary>Kích hoạt tài khoản cho một người bệnh chưa bài nào dùng, trả về client đã đăng nhập</summary>
    private async Task<(Patient Patient, HttpClient Http, string Token)> ActivateAsync(Func<HisDbContext, IQueryable<Patient>> pick)
    {
        using var db = _app.Database.Create();
        var patient = await pick(db).AsNoTracking().OrderBy(p => p.Id).FirstAsync(p => !db.PortalAccounts.Any(a => a.PatientId == p.Id));
        var code = await _app.IssueCodeAsync(patient.Id);
        var session = await Json(await _app.ApiClient().PostAsJsonAsync("/api/patient/activate",
            new { patientCode = patient.Code, dateOfBirth = patient.DateOfBirth, activationCode = code, password = Password }));
        var token = (string)session["token"]!;
        return (patient, _app.ApiClient(token), token);
    }

    private static IQueryable<Patient> WithFinishedVisit(HisDbContext db) =>
        db.Patients.Where(p => db.Encounters.Any(e => e.PatientId == p.Id && e.Status == EncounterStatus.Settled));

    [DbFact]
    public async Task Requests_without_a_valid_token_are_refused()
    {
        var (patient, _, token) = await ActivateAsync(db => db.Patients);
        foreach (var bad in new[] { null, "abc", token[..^4] + "AAAA" })
            foreach (var url in new[] { "me", "home", "visits", "bills", "appointments", "vaccinations" })
                Assert.Equal(HttpStatusCode.Unauthorized, (await _app.ApiClient(bad).GetAsync("/api/patient/" + url)).StatusCode);

        var wrong = await _app.ApiClient().PostAsJsonAsync("/api/patient/login", new { patientCode = patient.Code, password = "sai-mat-khau" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [DbFact]
    public async Task A_patient_sees_their_own_record_and_nobody_elses()
    {
        var (patient, http, _) = await ActivateAsync(WithFinishedVisit);
        var me = await Json(await http.GetAsync("/api/patient/me"));
        Assert.Equal(patient.Code, (string)me["code"]!);

        using var db = _app.Database.Create();
        var mine = await db.Encounters.Where(e => e.PatientId == patient.Id && e.Status != EncounterStatus.Cancelled).Select(e => e.Id).ToListAsync();
        var theirs = await db.Encounters.Where(e => e.PatientId != patient.Id && e.Status == EncounterStatus.Settled).Select(e => e.Id).FirstAsync();

        var visits = (await Json(await http.GetAsync("/api/patient/visits"))).AsArray();
        Assert.NotEmpty(visits);
        Assert.All(visits, v => Assert.Contains((int)v!["id"]!, mine));
        var bills = (await Json(await http.GetAsync("/api/patient/bills"))).AsArray();
        Assert.All(bills, b => Assert.Contains((int)b!["id"]!, mine));

        var detail = await Json(await http.GetAsync($"/api/patient/visits/{(int)visits[0]!["id"]!}"));
        Assert.NotNull(detail["results"]);
        var bill = await Json(await http.GetAsync($"/api/patient/bills/{(int)bills[0]!["id"]!}"));
        Assert.NotEmpty(bill["lines"]!.AsArray());

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/patient/visits/{theirs}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/patient/bills/{theirs}")).StatusCode);
        await Json(await http.GetAsync("/api/patient/home"));
        await Json(await http.GetAsync("/api/patient/vaccinations"));
    }

    [DbFact]
    public async Task Results_appear_only_after_a_doctor_approves_them()
    {
        var (patient, http, _) = await ActivateAsync(db => db.Patients.Where(p => db.OrderItems.Any(i => i.ServiceOrder!.Encounter!.PatientId == p.Id
            && i.ServiceOrder.Encounter.Status == EncounterStatus.Settled && i.ApprovedById != null)));
        using var db = _app.Database.Create();
        var item = await db.OrderItems.Include(i => i.ServiceOrder).Include(i => i.ServiceItem)
            .FirstAsync(i => i.ServiceOrder!.Encounter!.PatientId == patient.Id && i.ServiceOrder.Encounter.Status == EncounterStatus.Settled && i.ApprovedById != null);
        var url = $"/api/patient/visits/{item.ServiceOrder!.EncounterId}";

        var before = (await Json(await http.GetAsync(url)))["results"]!.AsArray().Count;
        // Bỏ duyệt thẳng trong CSDL: hồ sơ mẫu có thể đã ký số nên không sửa qua ứng dụng được
        await db.OrderItems.Where(i => i.Id == item.Id).ExecuteUpdateAsync(s => s.SetProperty(i => i.ApprovedById, (int?)null));
        Assert.Equal(before - 1, (await Json(await http.GetAsync(url)))["results"]!.AsArray().Count);
    }

    [DbFact]
    public async Task Booking_checking_in_and_cancelling()
    {
        var (_, http, _) = await ActivateAsync(db => db.Patients.Where(p => p.Phone != null && !db.Appointments.Any(a => a.PatientId == p.Id)));
        var (_, stranger, _) = await ActivateAsync(db => db.Patients.Where(p => !db.Appointments.Any(a => a.PatientId == p.Id)));
        var room = (int)(await Json(await http.GetAsync("/api/patient/rooms")))[0]!["id"]!;
        Task<HttpResponseMessage> Book(DateTime at) => http.PostAsJsonAsync("/api/patient/appointments", new { roomId = room, scheduledAt = at, reason = "Tái khám" });

        var past = await Json(await Book(DateTime.Now.AddDays(-1)), HttpStatusCode.BadRequest);
        Assert.NotEmpty((string)past["error"]!);
        var first = (int)(await Json(await Book(DateTime.Today.AddDays(3).AddHours(8))))["id"]!;
        await Json(await Book(DateTime.Today.AddDays(4).AddHours(8)));
        await Json(await Book(DateTime.Today.AddDays(5).AddHours(8)));
        await Json(await Book(DateTime.Today.AddDays(6).AddHours(8)), HttpStatusCode.BadRequest); // tối đa 3 lịch chờ

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/patient/appointments/{first}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/patient/appointments/{first}/ticket", null)).StatusCode);
        // Lịch ba ngày nữa: chưa lấy số được
        await Json(await http.PostAsync($"/api/patient/appointments/{first}/ticket", null), HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsync($"/api/patient/appointments/{first}/cancel", null)).StatusCode);

        using var db = _app.Database.Create();
        var today = await db.Appointments.OrderByDescending(a => a.Id).FirstAsync(a => a.Id != first && a.Status == AppointmentStatus.Booked && a.PatientId != null);
        today.ScheduledAt = DateTime.Today.AddHours(23);
        await db.SaveChangesAsync();
        var one = (int)(await Json(await http.PostAsync($"/api/patient/appointments/{today.Id}/ticket", null)))["number"]!;
        Assert.Equal(one, (int)(await Json(await http.PostAsync($"/api/patient/appointments/{today.Id}/ticket", null)))["number"]!);
        Assert.Equal(one, (int)(await Json(await http.GetAsync("/api/patient/home")))["ticket"]!["number"]!);
        var listed = (await Json(await http.GetAsync("/api/patient/appointments"))).AsArray().Single(a => (int)a!["id"]! == today.Id)!;
        Assert.Equal(one, (int)listed["ticket"]!);
        Assert.False((bool)listed["canCheckIn"]!);
    }

    [DbFact]
    public async Task Booking_a_doctor_uses_the_free_slots_of_their_schedule()
    {
        var (_, first, _) = await ActivateAsync(db => db.Patients.Where(p => p.Phone != null && !db.Appointments.Any(a => a.PatientId == p.Id)));
        var (_, second, _) = await ActivateAsync(db => db.Patients.Where(p => p.Phone != null && !db.Appointments.Any(a => a.PatientId == p.Id)));
        var day = DateTime.Today.AddDays(9);
        int doctor, room, otherRoom;
        using (var db = _app.Database.Create())
        {
            doctor = await db.Users.Where(u => u.Role == AppRoles.Doctor).OrderBy(u => u.Id).Select(u => u.Id).FirstAsync();
            var rooms = await db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).Select(r => r.Id).ToListAsync();
            (room, otherRoom) = (rooms[0], rooms[1]);
        }
        using (var scope = _app.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<AppointmentService>();
            var data = scope.ServiceProvider.GetRequiredService<HisDbContext>();
            await using var tx = await data.Database.BeginTransactionAsync();
            await service.AddScheduleAsync(doctor, room, day.DayOfWeek, new TimeOnly(8, 0), new TimeOnly(9, 0));
            // Cùng bác sĩ không thể ngồi hai phòng cùng lúc
            await Assert.ThrowsAsync<BusinessException>(() => service.AddScheduleAsync(doctor, otherRoom, day.DayOfWeek, new TimeOnly(8, 30), new TimeOnly(10, 0)));
            await tx.CommitAsync();
        }

        var listed = (await Json(await first.GetAsync($"/api/patient/doctors?roomId={room}"))).AsArray().Single(d => (int)d!["id"]! == doctor)!;
        Assert.Contains(day.ToString("yyyy-MM-dd"), listed["dates"]!.AsArray().Select(d => (string)d!));
        var url = $"/api/patient/slots?doctorId={doctor}&roomId={room}&date={day:yyyy-MM-dd}";
        var slots = (await Json(await first.GetAsync(url))).AsArray();
        Assert.Equal(new[] { day.AddHours(8), day.AddHours(8.5) }, slots.Select(s => (DateTime)s!["at"]!));
        var capacity = (int)slots[0]!["left"]!;

        Task<HttpResponseMessage> Book(HttpClient http, DateTime at) =>
            http.PostAsJsonAsync("/api/patient/appointments", new { roomId = room, doctorId = doctor, scheduledAt = at });
        await Json(await Book(first, day.AddHours(10)), HttpStatusCode.BadRequest); // ngoài ca
        await Json(await Book(first, day.AddHours(8)));
        Assert.Equal(capacity - 1, (int)(await Json(await first.GetAsync(url)))[0]!["left"]!);
        for (var i = 1; i < capacity; i++)
        {
            var (_, more, _) = await ActivateAsync(db => db.Patients.Where(p => p.Phone != null && !db.Appointments.Any(a => a.PatientId == p.Id)));
            await Json(await Book(more, day.AddHours(8)));
        }
        await Json(await Book(second, day.AddHours(8)), HttpStatusCode.BadRequest); // đã đầy
        await Json(await Book(second, day.AddHours(8.5)));
        var mine = (await Json(await second.GetAsync("/api/patient/appointments")))[0]!;
        Assert.False(string.IsNullOrEmpty((string?)mine["doctor"]));
    }

    [DbFact]
    public async Task Days_off_remove_slots_and_the_web_forms_book_a_doctor()
    {
        var admin = await _app.LoginAsync("admin");
        var day = DateTime.Today.AddDays(16);
        var holiday = day.AddDays(1);
        int doctor, room;
        using (var db = _app.Database.Create())
        {
            doctor = await db.Users.Where(u => u.Role == AppRoles.Doctor).OrderByDescending(u => u.Id).Select(u => u.Id).FirstAsync();
            room = await db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).Skip(2).Select(r => r.Id).FirstAsync();
        }
        const string page = "/Catalog/Schedules";
        await admin.PostAsync("/Catalog/AddSchedule", page, ("doctorId", $"{doctor}"), ("roomId", $"{room}"),
            ("weekdays", $"{day.DayOfWeek}"), ("weekdays", $"{holiday.DayOfWeek}"), ("start", "08:00"), ("end", "09:00"));

        var http = _app.ApiClient();
        var free = $"/Slots/Free?doctorId={doctor}&roomId={room}&date={day:yyyy-MM-dd}";
        Assert.Equal("08:00", (string)(await Json(await http.GetAsync(free)))[0]!["time"]!);
        async Task<List<string>> Dates() => (await Json(await http.GetAsync($"/Slots/Doctors?roomId={room}&days=30"))).AsArray()
            .Single(d => (int)d!["id"]! == doctor)!["dates"]!.AsArray().Select(d => (string)d!).ToList();
        Assert.Contains($"{day:yyyy-MM-dd}", await Dates());

        // Đặt lịch khách trên web, chọn bác sĩ
        var guest = _app.Anonymous();
        Assert.NotNull((await guest.GetAsync("/Booking")).Document.QuerySelector("[data-slot-picker]"));
        var booked = await guest.PostAsync("/Booking/Book", "/Booking", ("fullName", "Khách Web"), ("phone", "0933222111"),
            ("roomId", $"{room}"), ("doctorId", $"{doctor}"), ("scheduledAt", $"{day:yyyy-MM-dd}T08:00"));
        using (var db = _app.Database.Create())
            Assert.Equal(doctor, (await db.Appointments.SingleAsync(a => a.Phone == "0933222111")).DoctorId);

        // Bác sĩ nghỉ: hết ngày, hết khung giờ, và báo số lịch đã đặt cần liên hệ
        var off = await admin.PostAsync("/Catalog/AddDayOff", page, ("doctorId", $"{doctor}"), ("from", $"{day:yyyy-MM-dd}"), ("to", $"{day:yyyy-MM-dd}"), ("reason", "Hội nghị"));
        Assert.Contains("Có 1 lịch hẹn", off.Html);
        Assert.DoesNotContain($"{day:yyyy-MM-dd}", await Dates());
        Assert.Empty((await Json(await http.GetAsync(free))).AsArray());

        // Ngày lễ: cả bệnh viện không nhận lịch, kể cả lịch không chọn bác sĩ
        await admin.PostAsync("/Catalog/AddDayOff", page, ("doctorId", ""), ("from", $"{holiday:yyyy-MM-dd}"), ("to", $"{holiday:yyyy-MM-dd}"));
        Assert.DoesNotContain($"{holiday:yyyy-MM-dd}", await Dates());
        var refused = await Json(await http.PostAsJsonAsync("/api/patient/guest-booking",
            new { fullName = "Khách Lễ", phone = "0933222112", roomId = room, scheduledAt = holiday.AddHours(8) }), HttpStatusCode.BadRequest);
        Assert.Contains("nghỉ", (string)refused["error"]!);

        foreach (var id in (await admin.GetAsync(page)).Document.QuerySelectorAll("form[action*=DeleteDayOff] input[name=id]").Select(i => i.GetAttribute("value")).ToList())
            await admin.PostAsync("/Catalog/DeleteDayOff", page, ("id", id));
        Assert.Contains($"{day:yyyy-MM-dd}", await Dates());
        Assert.NotNull((await admin.GetAsync("/Appointment")).Document.QuerySelector("[data-slot-picker]"));
    }

    [DbFact]
    public async Task Changing_the_password_or_signing_out_ends_old_sessions()
    {
        var (patient, http, _) = await ActivateAsync(db => db.Patients);
        await Json(await http.PostAsJsonAsync("/api/patient/password", new { currentPassword = "sai", newPassword = "MatKhauMoi@1" }), HttpStatusCode.BadRequest);
        var changed = await Json(await http.PostAsJsonAsync("/api/patient/password", new { currentPassword = Password, newPassword = "MatKhauMoi@1" }));
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/patient/me")).StatusCode);

        var fresh = _app.ApiClient((string)changed["token"]!);
        await Json(await fresh.GetAsync("/api/patient/me"));
        Assert.Equal(HttpStatusCode.NoContent, (await fresh.PostAsync("/api/patient/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fresh.GetAsync("/api/patient/me")).StatusCode);
        await Json(await _app.ApiClient().PostAsJsonAsync("/api/patient/login", new { patientCode = patient.Code, password = "MatKhauMoi@1" }));
    }

    [DbFact]
    public async Task Guest_booking_and_messages_in_the_chosen_language()
    {
        var http = _app.ApiClient();
        http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var room = (int)(await Json(await http.GetAsync("/api/patient/rooms")))[0]!["id"]!;
        var bad = await Json(await http.PostAsJsonAsync("/api/patient/guest-booking",
            new { fullName = "Khách Mới", phone = "12", roomId = room, scheduledAt = DateTime.Today.AddDays(2).AddHours(9) }), HttpStatusCode.BadRequest);
        Assert.Contains("digits", (string)bad["error"]!);
        var ok = await Json(await http.PostAsJsonAsync("/api/patient/guest-booking",
            new { fullName = "Khách Mới", phone = "0911222333", roomId = room, scheduledAt = DateTime.Today.AddDays(2).AddHours(9) }));
        Assert.StartsWith("LH", (string)ok["number"]!);
    }
}

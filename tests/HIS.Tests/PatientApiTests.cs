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

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HIS.Tests;

public class CheckoutWebApp : PatientAppWebApp
{
    public const string Secret = "CHUOIBIMATKIEMTHU";
    protected override IEnumerable<(string Key, string Value)> Settings =>
        base.Settings.Concat(new[] { ("His:VnPayTmnCode", "KIEMTHU1"), ("His:VnPayHashSecret", Secret) });
}

/// <summary>Đặt lịch theo chuyên khoa, chọn bảo hiểm, thanh toán VNPay và đưa tiền vào hồ sơ khám</summary>
public class CheckoutTests : IClassFixture<CheckoutWebApp>
{
    private readonly CheckoutWebApp _app;
    public CheckoutTests(CheckoutWebApp app) => _app = app;

    private static async Task<JsonNode> Json(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"{response.RequestMessage?.RequestUri}: {response.StatusCode} {body}");
        return JsonNode.Parse(body)!;
    }

    private static string Signed(string txn, decimal amount, string secret)
    {
        var query = VnPay.Query(new Dictionary<string, string>
        {
            ["vnp_TxnRef"] = txn, ["vnp_Amount"] = ((long)(amount * 100)).ToString(), ["vnp_ResponseCode"] = "00",
            ["vnp_TransactionStatus"] = "00", ["vnp_TransactionNo"] = "14000001", ["vnp_OrderInfo"] = "Phi kham",
        });
        return $"{query}&vnp_SecureHash={VnPay.Sign(secret, query)}";
    }

    [DbFact]
    public async Task Booking_by_specialty_then_insurance_payment_and_refund()
    {
        var admin = await _app.LoginAsync("admin");
        int doctor, room, encounter;
        ServiceItem exam;
        using (var db = _app.Database.Create())
        {
            exam = await db.Services.Where(s => s.Group == ServiceGroup.Exam && s.IsActive && s.IsBhyt && s.FeePrice > 0).OrderBy(s => s.Id).FirstAsync();
            doctor = await db.Users.Where(u => u.Role == AppRoles.Doctor).OrderBy(u => u.Id).Select(u => u.Id).FirstAsync();
            room = await db.Rooms.Where(r => r.Type == RoomType.Clinic && r.IsActive).OrderBy(r => r.Code).Select(r => r.Id).FirstAsync();
            encounter = await db.Encounters.Where(e => e.Status == EncounterStatus.Waiting && !db.Payments.Any(p => p.EncounterId == e.Id)).Select(e => e.Id).FirstAsync();
        }
        await admin.PostAsync("/Catalog/SaveSpecialty", "/Catalog/Specialties", ("id", "0"), ("name", "Tim mạch"), ("serviceItemId", $"{exam.Id}"), ("isActive", "true"));
        int specialty;
        using (var db = _app.Database.Create()) specialty = (await db.Specialties.SingleAsync()).Id;
        await admin.PostAsync("/Catalog/SaveDoctor", "/Catalog/Specialties", ("doctorId", $"{doctor}"), ("specialtyId", $"{specialty}"));
        foreach (var weekday in Enum.GetNames<DayOfWeek>())
            await admin.PostAsync("/Catalog/AddSchedule", "/Catalog/Schedules", ("doctorId", $"{doctor}"), ("roomId", $"{room}"), ("weekdays", weekday), ("start", "08:00"), ("end", "10:00"));

        var http = _app.ApiClient();
        var listed = (await Json(await http.GetAsync("/api/patient/specialties"))).AsArray().Single()!;
        Assert.Equal(exam.FeePrice, (decimal)listed["fee"]!);
        Assert.Equal(doctor, (int)(await Json(await http.GetAsync($"/api/patient/doctors?specialtyId={specialty}")))[0]!["id"]!);

        async Task<string> Book(string phone, int hour)
        {
            var booked = await Json(await http.PostAsJsonAsync("/api/patient/guest-booking", new
            { fullName = "Khách Chuyên Khoa", phone, roomId = room, doctorId = doctor, scheduledAt = DateTime.Today.AddDays(2).AddHours(hour) }));
            return (string)booked["payToken"]!;
        }
        var token = await Book("0955000001", 8);
        var url = $"/api/patient/checkout/{token}";
        Assert.Equal(exam.FeePrice, (decimal)(await Json(await http.GetAsync(url)))["feeAmount"]!);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/patient/checkout/" + new string('0', 32))).StatusCode);

        // BHYT đúng tuyến, phí khám dưới ngưỡng: không phải trả trước
        var bhyt = await Json(await http.PostAsJsonAsync(url, new { coverage = "bhyt", cardNo = "DN4797912345678" }));
        Assert.Equal(0m, (decimal)bhyt["amount"]!);
        Assert.Null((string?)bhyt["payUrl"]);
        await Json(await http.PostAsJsonAsync(url, new { coverage = "bhyt", cardNo = "123" }), HttpStatusCode.BadRequest);
        await Json(await http.PostAsJsonAsync(url, new { coverage = "private" }), HttpStatusCode.BadRequest);

        // Bảo hiểm tư nhân: trả đủ giá thu phí qua VNPay
        async Task<(string Txn, decimal Amount)> Start(string checkout)
        {
            var chosen = await Json(await http.PostAsJsonAsync(checkout, new { coverage = "private", insurer = "Bảo hiểm Thử", policyNo = "HD-001" }));
            var pay = new Uri((string)chosen["payUrl"]!);
            Assert.Equal("sandbox.vnpayment.vn", pay.Host);
            var values = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(pay.Query).ToDictionary(v => v.Key, v => v.Value.ToString());
            Assert.True(VnPay.Verify(CheckoutWebApp.Secret, values));
            return (values["vnp_TxnRef"], (decimal)chosen["amount"]!);
        }
        var (txn, amount) = await Start(url);
        Assert.Equal(exam.FeePrice, amount);

        // Chữ ký sai hoặc số tiền sai thì không ghi nhận
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/Checkout/VnPayReturn?" + Signed(txn, amount, "sai"))).StatusCode);
        Assert.Equal("97", (string)(await Json(await http.GetAsync("/Checkout/VnPayIpn?" + Signed(txn, amount, "sai"))))["RspCode"]!);
        Assert.Equal("04", (string)(await Json(await http.GetAsync("/Checkout/VnPayIpn?" + Signed(txn, amount + 1000, CheckoutWebApp.Secret))))["RspCode"]!);
        Assert.Equal("00", (string)(await Json(await http.GetAsync("/Checkout/VnPayIpn?" + Signed(txn, amount, CheckoutWebApp.Secret))))["RspCode"]!);
        Assert.Equal("02", (string)(await Json(await http.GetAsync("/Checkout/VnPayIpn?" + Signed(txn, amount, CheckoutWebApp.Secret))))["RspCode"]!);
        Assert.Equal(amount, (decimal)(await Json(await http.GetAsync(url)))["paid"]!);
        await Json(await http.PostAsJsonAsync(url, new { coverage = "private", insurer = "Bảo hiểm Thử", policyNo = "HD-001" }), HttpStatusCode.BadRequest);
        // Cổng giả lập không mở khi đã cấu hình VNPay
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/Checkout/Simulator?txn={txn}")).StatusCode);

        // Đến khám: tiền đã trả thành phiếu thu trên hồ sơ
        using (var scope = _app.Services.CreateScope())
        {
            var data = scope.ServiceProvider.GetRequiredService<HisDbContext>();
            await using var tx = await data.Database.BeginTransactionAsync();
            var appointment = await data.Appointments.SingleAsync(a => a.PayToken == token);
            await scope.ServiceProvider.GetRequiredService<AppointmentService>().MarkArrivedAsync(appointment.Id, await data.Encounters.SingleAsync(e => e.Id == encounter));
            await tx.CommitAsync();
        }
        using (var db = _app.Database.Create())
        {
            var payment = await db.Payments.SingleAsync(p => p.EncounterId == encounter);
            Assert.Equal((PaymentKind.Prepayment, PaymentMethod.Transfer, amount), (payment.Kind, payment.Method, payment.Amount));
        }

        // Trả rồi mà hủy lịch: vào danh sách cần hoàn
        var second = await Book("0955000002", 9);
        var (txn2, amount2) = await Start($"/api/patient/checkout/{second}");
        await Json(await http.GetAsync("/Checkout/VnPayIpn?" + Signed(txn2, amount2, CheckoutWebApp.Secret)));
        using (var scope = _app.Services.CreateScope())
        {
            var data = scope.ServiceProvider.GetRequiredService<HisDbContext>();
            var id = await data.Appointments.Where(a => a.PayToken == second).Select(a => a.Id).SingleAsync();
            await scope.ServiceProvider.GetRequiredService<AppointmentService>().CancelAsync(id, "Người bệnh báo bận");
        }
        var page = await admin.GetAsync("/OnlinePayment");
        var refund = page.Document.QuerySelectorAll("form[action*=Refunded] input[name=id]").Single().GetAttribute("value")!;
        await admin.PostAsync("/OnlinePayment/Refunded", "/OnlinePayment", ("id", refund));
        Assert.Empty((await admin.GetAsync("/OnlinePayment")).Document.QuerySelectorAll("form[action*=Refunded]"));
    }
}

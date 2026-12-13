using System.Security.Claims;
using System.Text;
using HIS.Web.Controllers;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace HIS.Tests;

public class IntegrationProtocolTests
{
    [Fact]
    public void Code128_patterns_and_checksum_are_valid()
    {
        Assert.Equal(107, Code128.Patterns.Length);
        Assert.Equal(107, Code128.Patterns.Distinct().Count());
        Assert.All(Code128.Patterns.Take(106), p => Assert.Equal((6, 11), (p.Length, p.Sum(c => c - '0'))));
        Assert.Equal(13, Code128.Patterns[106].Sum(c => c - '0'));
        // Số kiểm tra = (104 + 1×33 + 2×34) mod 103
        Assert.Equal(new[] { 104, 33, 34, (104 + 33 + 2 * 34) % 103, 106 }, Code128.Encode("AB"));
    }

    private const string Oru =
        "MSH|^~\\&|ANALYZER|LAB|HIS||20261213101500||ORU^R01|MSG001|P|2.3.1\rPID|1\rOBR|1|CD2612130001^^||CBC\rOBX|1|NM|WBC^Bach cau||7.2|G/L\rOBX|2|NM|RBC||4.5\r";

    [Fact]
    public void Hl7_result_message_is_read_and_acknowledged()
    {
        var report = Assert.Single(Hl7.Parse(Oru));
        Assert.Equal("CD2612130001", report.SampleId);
        Assert.Equal(new[] { new LabValue("WBC", "7.2"), new LabValue("RBC", "4.5") }, report.Values);
        Assert.Contains("\rMSA|AA|MSG001\r", Hl7.Ack(Oru, null));
        Assert.Contains("\rMSA|AE|MSG001|sai   mã\r", Hl7.Ack(Oru, "sai | mã"));
    }

    [Fact]
    public void Astm_records_and_checksum_are_read()
    {
        var report = Assert.Single(Astm.Parse("H|\\^&\rP|1\rO|1|CD1||^^^CBC\rR|1|^^^WBC|7.2|G/L\rR|2|^^^HGB|130|g/L\rL|1|N\r"));
        Assert.Equal(("CD1", 2, "WBC", "130"), (report.SampleId, report.Values.Count, report.Values[0].Code, report.Values[1].Value));
        Assert.Equal("06", Astm.Checksum(new byte[] { 0x03, 0x03 }));
        Assert.Equal("01", Astm.Checksum(new byte[] { 200, 57 }));
    }

    [Fact]
    public void Worklist_file_is_a_dicom_part_10_file()
    {
        var bytes = DicomWorklist.Write(new WorklistEntry(12, "BN01", "NGUYỄN VĂN AN", new DateTime(1980, 2, 3), Gender.Male, "Chụp X-quang ngực", new DateTime(2026, 12, 13, 8, 30, 0)), "79999");
        Assert.Equal("DICM", Encoding.ASCII.GetString(bytes, 128, 4));
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains("NGUYỄN^VĂN AN", text);
        Assert.Contains("A00000012", text);
        Assert.Contains("1.2.840.10008.1.2.1", text);
        Assert.Equal(DicomWorklist.StudyUid("79999", 12), DicomWorklist.StudyUid("79999", 12));
        Assert.True(DicomWorklist.StudyUid("79999", 12).Length <= 64);
    }

    [Theory]
    [InlineData("10.0.0.5", "10.0.0.5", true)]
    [InlineData("10.0.0.5", "::ffff:10.0.0.5", true)]
    [InlineData("10.0.0.5", "10.0.0.6", false)]
    [InlineData("", "127.0.0.1", false)]
    public void Analyzer_connections_are_limited_to_listed_addresses(string allowed, string remote, bool expected) =>
        Assert.Equal(expected, new AnalyzerSettings { AllowedIps = allowed }.Allows(System.Net.IPAddress.Parse(remote)));
}

public class WaveThreeDatabaseTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public WaveThreeDatabaseTests(TestDatabase database) => _database = database;

    private static string Unique() => Guid.NewGuid().ToString("N")[..10];
    private sealed class Accessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }
    private static CurrentUser Nobody() => new(new Accessor());

    [DbFact]
    public async Task Analyzer_result_is_stored_unapproved_on_the_order_named_by_the_tube_label()
    {
        var number = "CD" + Unique().ToUpperInvariant();
        int itemId;
        await using (var db = _database.Create())
        {
            var room = await db.Rooms.FirstAsync(r => r.Type == RoomType.Clinic);
            var service = new ServiceItem { Code = "XN" + Unique(), Name = "Xét nghiệm thử", Group = ServiceGroup.Lab };
            service.Parameters.Add(new LabParameter { Code = "WBC", Name = "Bạch cầu", RefHigh = 10 });
            var encounter = new Encounter
            {
                Number = "T" + Unique(), ExamRoomId = room.Id, DepartmentId = room.DepartmentId, Category = PatientCategory.Bhyt, Status = EncounterStatus.InExam,
                Patient = new Patient { Code = "BN" + Unique(), FullName = "NGƯỜI THỬ", DateOfBirth = new DateTime(1980, 1, 1) }
            };
            var order = new ServiceOrder { Number = number, Encounter = encounter, Items = { new ServiceOrderItem { ServiceItem = service } } };
            db.ServiceOrders.Add(order);
            await db.SaveChangesAsync();
            itemId = order.Items[0].Id;
        }

        async Task<int> Receive(string sample, params LabValue[] values)
        {
            await using var db = _database.Create();
            var audit = new AuditService(db, Nobody());
            var service = new AnalyzerService(db, new ParaclinicalService(db, Nobody()), audit);
            return await service.ReceiveAsync(new AnalyzerReport(sample, values.ToList()));
        }

        await Assert.ThrowsAsync<BusinessException>(() => Receive("KHONGCO", new LabValue("WBC", "1")));
        await Assert.ThrowsAsync<BusinessException>(() => Receive(number, new LabValue("LA", "1")));
        Assert.Equal(1, await Receive(number.ToLowerInvariant(), new LabValue("wbc", "12.5"), new LabValue("LA", "1")));
        await using var check = _database.Create();
        var item = await check.OrderItems.Include(i => i.Results).SingleAsync(i => i.Id == itemId);
        Assert.Equal((OrderItemStatus.InProgress, "12.5", "H"), (item.Status, item.Results[0].Value, item.Results[0].Flag));
        Assert.Null(item.ApprovedById);
    }

    private sealed class Recorder : MessageSender
    {
        public List<(string To, string Text)> Sent { get; } = new();
        public override Task SendSmsAsync(AlertSettings cfg, string to, string message, CancellationToken ct = default) { Sent.Add((to, message)); return Task.CompletedTask; }
    }

    [DbFact]
    public async Task Kiosk_numbers_are_sequential_and_a_reminder_is_sent_once()
    {
        var now = DateTime.Today.AddDays(40).AddHours(9);
        var his = new HisSettings { SmsReminders = true, HospitalName = "BV Thử" };
        var channel = new AlertSettings { SmsWebhookUrl = "http://sms.invalid/send" };
        var sender = new Recorder();
        int appointmentId;
        await using (var db = _database.Create())
        {
            var room = await db.Rooms.FirstAsync(r => r.Type == RoomType.Clinic);
            var appointment = new Appointment { Number = "LH" + Unique(), FullName = "NGƯỜI HẸN", Phone = "0900000001", RoomId = room.Id, ScheduledAt = now.AddHours(20), Reason = "đau bụng" };
            db.Appointments.Add(appointment);
            await db.SaveChangesAsync();
            appointmentId = appointment.Id;

            await using var tx = await db.Database.BeginTransactionAsync();
            var first = await KioskController.IssueAsync(db, false, null, now);
            var second = await KioskController.IssueAsync(db, true, appointmentId, now);
            var again = await KioskController.IssueAsync(db, false, appointmentId, now);
            Assert.Equal((1, 2, second.Id), (first.Number, second.Number, again.Id));
            await tx.CommitAsync();
        }

        async Task<int> Remind(DateTime at)
        {
            await using var db = _database.Create();
            return await new ReminderService(db, sender, Options.Create(channel), Options.Create(his)).SendDueAsync(at);
        }

        Assert.Equal(0, await Remind(now.Date.AddHours(23)));   // ngoài giờ gửi tin
        Assert.Equal(1, await Remind(now));
        Assert.Equal(0, await Remind(now.AddMinutes(10)));
        var message = Assert.Single(sender.Sent);
        Assert.Equal("0900000001", message.To);
        Assert.DoesNotContain("đau bụng", message.Text);
    }
}

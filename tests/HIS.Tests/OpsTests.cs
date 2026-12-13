using System.Net;
using System.Net.Sockets;
using System.Text;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace HIS.Tests;

public class OpsRulesTests
{
    [Fact]
    public void Secrets_are_stored_encrypted_and_a_lost_key_never_passes()
    {
        var protector = new SecretProtector(new EphemeralDataProtectionProvider());
        var stored = protector.Protect("JBSWY3DPEHPK3PXP");
        Assert.DoesNotContain("JBSWY3DPEHPK3PXP", stored);
        Assert.Equal("JBSWY3DPEHPK3PXP", protector.Unprotect(stored));
        Assert.Equal("BANRO", protector.Unprotect("BANRO"));
        Assert.Null(new SecretProtector(new EphemeralDataProtectionProvider()).Unprotect(stored));
    }

    [Theory]
    [InlineData("", "Admin", false)]
    [InlineData("Admin, Director", "Director", true)]
    [InlineData("Admin", "Doctor", false)]
    [InlineData("*", "Nurse", true)]
    public void Two_factor_is_required_by_role(string roles, string role, bool required) =>
        Assert.Equal(required, new SecuritySettings { TwoFactorRoles = roles }.RequiresTwoFactor(role));

    /// <summary>Máy chủ SMTP tối giản để kiểm tra thư thật được gửi đi đúng địa chỉ</summary>
    [Fact]
    public async Task Alert_email_is_sent_over_SMTP()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var received = new StringBuilder();
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
            await using var writer = new StreamWriter(client.GetStream(), Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 test");
            var data = false;
            while (await reader.ReadLineAsync() is { } line)
            {
                received.AppendLine(line);
                if (data) { if (line == ".") { data = false; await writer.WriteLineAsync("250 ok"); } continue; }
                if (line.StartsWith("DATA")) { data = true; await writer.WriteLineAsync("354 go"); }
                else if (line.StartsWith("QUIT")) { await writer.WriteLineAsync("221 bye"); break; }
                else await writer.WriteLineAsync("250 ok");
            }
        });
        var cfg = new AlertSettings { SmtpHost = "127.0.0.1", SmtpPort = ((IPEndPoint)listener.LocalEndpoint).Port, SmtpTls = false, EmailFrom = "his@benhvien.test", EmailTo = "quantri@benhvien.test" };
        await new MessageSender().SendEmailAsync(cfg, AlertSettings.Split(cfg.EmailTo), "Thu", "noi dung");
        await server.WaitAsync(TimeSpan.FromSeconds(10));
        listener.Stop();
        Assert.Contains("RCPT TO:<quantri@benhvien.test>", received.ToString());
        Assert.Contains("noi dung", received.ToString());
    }
}

public class OpsDatabaseTests : IClassFixture<TestDatabase>
{
    private readonly TestDatabase _database;
    public OpsDatabaseTests(TestDatabase database) => _database = database;

    private sealed class Outbox : MessageSender
    {
        public List<string> Sms { get; } = new();
        public bool Fail { get; set; }
        public override Task SendSmsAsync(AlertSettings cfg, string to, string message, CancellationToken ct = default)
        {
            if (Fail) throw new HttpRequestException("cổng SMS lỗi");
            Sms.Add($"{to}: {message}");
            return Task.CompletedTask;
        }
    }

    [DbFact]
    public async Task Alerts_are_raised_once_and_retried_until_delivered()
    {
        var cfg = Options.Create(new AlertSettings { SmsWebhookUrl = "http://sms.test", SmsTo = "0900000001" });
        var outbox = new Outbox { Fail = true };
        await using var db = _database.Create();
        db.SystemEvents.Add(new SystemEvent { Kind = SystemEvent.BackupOk, Key = "backup", Message = "ok", At = DateTime.Now.AddHours(-30) });
        await db.SaveChangesAsync();
        var alerts = new AlertService(db, cfg, outbox);
        await alerts.CheckAsync(DateTime.Now, diskFreePercent: 3);
        await alerts.CheckAsync(DateTime.Now, diskFreePercent: 3);
        Assert.Equal(2, await db.SystemEvents.CountAsync(e => e.Kind != SystemEvent.BackupOk));

        Assert.Equal(0, await alerts.DispatchAsync(DateTime.Now));
        outbox.Fail = false;
        Assert.Equal(2, await alerts.DispatchAsync(DateTime.Now));
        Assert.Equal(0, await alerts.DispatchAsync(DateTime.Now));
        Assert.Equal(2, outbox.Sms.Count);
    }

    [DbFact]
    public async Task Locking_an_account_raises_an_alert()
    {
        for (var i = 0; i < 3; i++)
        {
            await using var db = _database.Create();
            await new StaffLoginService(db, Options.Create(new SecuritySettings { MaxFailedLogins = 3 })).VerifyAsync("thungan", "sai");
        }
        await using var check = _database.Create();
        Assert.Single(await check.SystemEvents.Where(e => e.Kind == "account-locked").ToListAsync());
    }
}

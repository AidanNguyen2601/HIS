using static HIS.Web.Infrastructure.Lang;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Cổng nhận kết quả từ máy xét nghiệm (mục "Analyzers"). Mặc định tắt.</summary>
public class AnalyzerSettings
{
    /// <summary>Cổng HL7 v2 qua MLLP (0 = tắt)</summary>
    public int Hl7Port { get; set; }
    /// <summary>Cổng ASTM E1381/E1394 qua TCP (0 = tắt)</summary>
    public int AstmPort { get; set; }
    /// <summary>Địa chỉ máy được phép kết nối, phân cách bằng dấu phẩy. Để trống = từ chối mọi kết nối.</summary>
    public string AllowedIps { get; set; } = "";
    public string BindAddress { get; set; } = "0.0.0.0";

    public bool Allows(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return AlertSettings.Split(AllowedIps).Any(a => IPAddress.TryParse(a, out var ip) && ip.Equals(address));
    }
}

public record AnalyzerReport(string SampleId, List<LabValue> Values);
public record LabValue(string Code, string? Value);

public static class Hl7
{
    private static string Component(string field) => field.Split('^')[0].Trim();

    /// <summary>Đọc ORU^R01: mỗi OBR là một mẫu (mã mẫu ở OBR-2, không có thì OBR-3), mỗi OBX một chỉ số</summary>
    public static List<AnalyzerReport> Parse(string message)
    {
        var reports = new List<AnalyzerReport>();
        foreach (var segment in message.Split('\r', '\n'))
        {
            var f = segment.Split('|');
            string At(int i) => i < f.Length ? f[i] : "";
            if (f[0] == "OBR")
            {
                var id = Component(At(2));
                reports.Add(new AnalyzerReport(id.Length > 0 ? id : Component(At(3)), new()));
            }
            else if (f[0] == "OBX" && reports.Count > 0 && Component(At(3)).Length > 0)
                reports[^1].Values.Add(new LabValue(Component(At(3)), Component(At(5))));
        }
        return reports;
    }

    /// <summary>Bản tin ACK: AA = đã nhận, AE = từ chối kèm lý do</summary>
    public static string Ack(string message, string? error)
    {
        var msh = message.Split('\r', '\n').FirstOrDefault(s => s.StartsWith("MSH"))?.Split('|') ?? Array.Empty<string>();
        string At(int i) => i < msh.Length ? msh[i] : "";
        // MSH-1 chính là dấu phân cách nên MSH-n nằm ở vị trí n-1
        var control = At(9);
        var reason = (error ?? "").Replace('|', ' ').Replace('\r', ' ').Replace('\n', ' ');
        return $"MSH|^~\\&|HIS||{At(2)}|{At(3)}|{DateTime.Now:yyyyMMddHHmmss}||ACK^R01|{control}|P|{(At(11).Length > 0 ? At(11) : "2.3.1")}\r" +
               $"MSA|{(error == null ? "AA" : "AE")}|{control}{(error == null ? "" : "|" + reason)}\r";
    }
}

public static class Astm
{
    public const byte Stx = 0x02, Etx = 0x03, Eot = 0x04, Enq = 0x05, Ack = 0x06, Nak = 0x15, Etb = 0x17;

    /// <summary>frame = số khung + nội dung + ETX/ETB; checksum là tổng byte mod 256, viết 2 chữ số hex</summary>
    public static string Checksum(ReadOnlySpan<byte> frame)
    {
        var sum = 0;
        foreach (var b in frame) sum += b;
        return (sum % 256).ToString("X2");
    }

    /// <summary>Đọc bản ghi E1394: O mang mã mẫu, R mang chỉ số của mẫu đó</summary>
    public static List<AnalyzerReport> Parse(string records)
    {
        var reports = new List<AnalyzerReport>();
        foreach (var record in records.Split('\r', '\n'))
        {
            var f = record.Split('|');
            string At(int i) => i < f.Length ? f[i] : "";
            if (f[0] == "O") reports.Add(new AnalyzerReport(At(2).Split('^')[0].Trim(), new()));
            else if (f[0] == "R" && reports.Count > 0)
            {
                // Universal Test ID dạng ^^^MÃ
                var code = At(2).Split('^').Skip(3).FirstOrDefault() ?? At(2).Trim('^');
                if (code.Trim().Length > 0) reports[^1].Values.Add(new LabValue(code.Trim(), At(3).Split('^')[0].Trim()));
            }
        }
        return reports;
    }
}

/// <summary>Ghi kết quả máy gửi về vào chỉ định, ở trạng thái CHƯA DUYỆT</summary>
public class AnalyzerService
{
    private readonly HisDbContext _db;
    private readonly ParaclinicalService _paraclinical;
    private readonly AuditService _audit;
    public AnalyzerService(HisDbContext db, ParaclinicalService paraclinical, AuditService audit) { _db = db; _paraclinical = paraclinical; _audit = audit; }

    /// <summary>Mã mẫu là số phiếu chỉ định in trên nhãn ống. Trả về số chỉ số đã ghi.</summary>
    public async Task<int> ReceiveAsync(AnalyzerReport report)
    {
        var id = report.SampleId.Trim().ToUpperInvariant();
        var order = await _db.ServiceOrders.Include(o => o.Encounter).Include(o => o.Items).ThenInclude(i => i.ServiceItem).ThenInclude(s => s!.Parameters)
            .Include(o => o.Items).ThenInclude(i => i.Results).AsSplitQuery().FirstOrDefaultAsync(o => o.Number == id)
            ?? throw new BusinessException(L("Không tìm thấy mã mẫu {0}.", id));
        var enc = order.Encounter!;
        if (enc.Status == EncounterStatus.Cancelled) throw new BusinessException(L("Hồ sơ đã hủy."));
        var saved = 0;
        foreach (var item in order.Items.Where(i => i.ServiceItem!.Group == ServiceGroup.Lab && i.Status is OrderItemStatus.Ordered or OrderItemStatus.InProgress))
        {
            var parameters = item.ServiceItem!.Parameters;
            var matched = report.Values.Select(v => (Parameter: parameters.FirstOrDefault(p => string.Equals(p.Code, v.Code, StringComparison.OrdinalIgnoreCase)), v.Value))
                .Where(x => x.Parameter != null && !string.IsNullOrWhiteSpace(x.Value)).ToList();
            if (matched.Count == 0) continue;
            // Giữ các chỉ số đã có mà lần gửi này không nhắc tới
            var values = item.Results.ToDictionary(r => r.LabParameterId, r => (string?)r.Value);
            foreach (var (parameter, value) in matched) values[parameter!.Id] = value!.Length > 100 ? value[..100] : value;
            await _paraclinical.SaveLabAsync(item, enc, values, item.Conclusion, approve: false);
            await _audit.LogAsync("Nhận kết quả từ máy xét nghiệm", "ServiceOrderItem", item.Id, enc.PatientId, $"{order.Number} – {item.ServiceItem.Code}");
            saved += matched.Count;
        }
        if (saved == 0) throw new BusinessException(L("Mẫu {0} không có chỉ số nào đang chờ kết quả khớp mã máy gửi.", id));
        return saved;
    }
}

/// <summary>Nghe kết nối TCP từ máy xét nghiệm. Giao thức không có xác thực nên chỉ nhận từ địa chỉ trong danh sách.</summary>
public class AnalyzerListener : BackgroundService
{
    private const int MaxMessage = 1 << 20;
    private readonly IServiceScopeFactory _scopes;
    private readonly AnalyzerSettings _cfg;
    private readonly ILogger<AnalyzerListener> _log;
    public AnalyzerListener(IServiceScopeFactory scopes, IOptions<AnalyzerSettings> cfg, ILogger<AnalyzerListener> log)
    { _scopes = scopes; _cfg = cfg.Value; _log = log; }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(
        ListenAsync(_cfg.Hl7Port, "HL7", ServeHl7Async, stop),
        ListenAsync(_cfg.AstmPort, "ASTM", ServeAstmAsync, stop));

    private async Task ListenAsync(int port, string name, Func<NetworkStream, CancellationToken, Task> serve, CancellationToken stop)
    {
        if (port <= 0) return;
        var listener = new TcpListener(IPAddress.Parse(_cfg.BindAddress), port);
        try
        {
            listener.Start();
            _log.LogInformation("Nhận kết quả {Protocol} ở cổng {Port}", name, port);
            while (!stop.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stop);
                _ = Task.Run(async () =>
                {
                    using (client)
                    {
                        var remote = ((IPEndPoint)client.Client.RemoteEndPoint!).Address;
                        if (!_cfg.Allows(remote)) { _log.LogWarning("Từ chối kết nối {Protocol} từ {Address}: không có trong Analyzers:AllowedIps", name, remote); return; }
                        try { await serve(client.GetStream(), stop); }
                        catch (Exception ex) when (ex is not OperationCanceledException) { _log.LogWarning(ex, "Kết nối {Protocol} từ {Address} lỗi", name, remote); }
                    }
                }, stop);
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException ex) { _log.LogError(ex, "Không mở được cổng {Port} cho {Protocol}", port, name); }
        finally { listener.Stop(); }
    }

    /// <summary>Ghi mọi mẫu của một bản tin trong một giao dịch; trả lý do nếu bị từ chối</summary>
    private async Task<string?> StoreAsync(List<AnalyzerReport> reports)
    {
        if (reports.Count == 0) return "Không có kết quả trong bản tin.";
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HisDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<AnalyzerService>();
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var report in reports) await service.ReceiveAsync(report);
            await tx.CommitAsync();
            return null;
        }
        catch (BusinessException ex) { _log.LogWarning("Không nhận kết quả máy xét nghiệm: {Reason}", ex.Message); return ex.Message; }
        catch (Exception ex) { _log.LogError(ex, "Lỗi khi ghi kết quả máy xét nghiệm"); return "Lỗi hệ thống."; }
    }

    private static async Task<int> ReadByteAsync(NetworkStream stream, byte[] one, CancellationToken stop)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop);
        idle.CancelAfter(TimeSpan.FromMinutes(10));
        return await stream.ReadAsync(one, idle.Token) == 0 ? -1 : one[0];
    }

    /// <summary>MLLP: 0x0B bản tin 0x1C 0x0D</summary>
    private async Task ServeHl7Async(NetworkStream stream, CancellationToken stop)
    {
        var one = new byte[1];
        var buffer = new MemoryStream();
        var inside = false;
        while (await ReadByteAsync(stream, one, stop) is >= 0 and var b)
        {
            if (b == 0x0B) { buffer.SetLength(0); inside = true; }
            else if (b == 0x1C && inside)
            {
                inside = false;
                var message = Encoding.UTF8.GetString(buffer.ToArray());
                var ack = Hl7.Ack(message, await StoreAsync(Hl7.Parse(message)));
                await stream.WriteAsync((byte[])[0x0B, .. Encoding.UTF8.GetBytes(ack), 0x1C, 0x0D], stop);
            }
            else if (inside)
            {
                if (buffer.Length >= MaxMessage) return;
                buffer.WriteByte((byte)b);
            }
        }
    }

    /// <summary>E1381: ENQ → ACK, mỗi khung đúng checksum → ACK, EOT kết thúc phiên rồi mới ghi</summary>
    private async Task ServeAstmAsync(NetworkStream stream, CancellationToken stop)
    {
        var one = new byte[1];
        var text = new MemoryStream();
        var frame = new MemoryStream();
        while (await ReadByteAsync(stream, one, stop) is >= 0 and var b)
        {
            if (b == Astm.Enq) { text.SetLength(0); await stream.WriteAsync((byte[])[Astm.Ack], stop); }
            else if (b == Astm.Stx)
            {
                frame.SetLength(0);
                while (true)
                {
                    var c = await ReadByteAsync(stream, one, stop);
                    if (c < 0 || frame.Length >= MaxMessage) return;
                    frame.WriteByte((byte)c);
                    if (c is Astm.Etx or Astm.Etb) break;
                }
                var sum = new char[2];
                for (var i = 0; i < 2; i++) sum[i] = (char)Math.Max(0, await ReadByteAsync(stream, one, stop));
                var body = frame.ToArray();
                var ok = body.Length >= 2 && string.Equals(Astm.Checksum(body), new string(sum), StringComparison.OrdinalIgnoreCase);
                if (ok)
                {
                    if (text.Length + body.Length > MaxMessage) return;
                    text.Write(body, 1, body.Length - 2);
                }
                await stream.WriteAsync((byte[])[ok ? Astm.Ack : Astm.Nak], stop);
            }
            else if (b == Astm.Eot && text.Length > 0)
            {
                await StoreAsync(Astm.Parse(Encoding.UTF8.GetString(text.ToArray())));
                text.SetLength(0);
            }
        }
    }
}

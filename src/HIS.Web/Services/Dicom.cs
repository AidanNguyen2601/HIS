using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>Một chỉ định chẩn đoán hình ảnh đang chờ, để máy chụp lấy về qua Modality Worklist</summary>
public record WorklistEntry(int OrderItemId, string PatientCode, string PatientName, DateTime BirthDate, Gender Gender, string Procedure, DateTime ScheduledAt);

/// <summary>Ghi file worklist DICOM (Part 10, Explicit VR Little Endian) cho Orthanc hoặc máy chủ PACS đọc từ thư mục</summary>
public static class DicomWorklist
{
    public static string Accession(int orderItemId) => $"A{orderItemId:00000000}";

    /// <summary>UID ổn định theo cơ sở và chỉ định (gốc 2.25 = số nguyên 128 bit)</summary>
    public static string StudyUid(string hospitalCode, int orderItemId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{hospitalCode}:{orderItemId}"));
        return "2.25." + new BigInteger(hash.AsSpan(0, 16), isUnsigned: true, isBigEndian: true);
    }

    public static string Modality(string serviceName)
    {
        var n = serviceName.ToLowerInvariant();
        if (n.Contains("x-quang") || n.Contains("xquang")) return "DX";
        if (n.Contains("cắt lớp") || n.Contains("ct ") || n.StartsWith("ct")) return "CT";
        if (n.Contains("cộng hưởng") || n.Contains("mri")) return "MR";
        if (n.Contains("siêu âm")) return "US";
        if (n.Contains("điện tim")) return "ECG";
        if (n.Contains("nội soi")) return "ES";
        return "OT";
    }

    public static byte[] Write(WorklistEntry e, string hospitalCode)
    {
        var uid = StudyUid(hospitalCode, e.OrderItemId);
        var accession = Accession(e.OrderItemId);
        var space = e.PatientName.Trim().IndexOf(' ');
        var name = space < 0 ? e.PatientName.Trim() : e.PatientName.Trim()[..space] + "^" + e.PatientName.Trim()[(space + 1)..];
        var modality = Modality(e.Procedure);
        var description = e.Procedure.Length > 64 ? e.Procedure[..64] : e.Procedure;

        var step = Join(
            Element(0x0008, 0x0060, "CS", modality),
            Element(0x0040, 0x0001, "AE", ""),
            Element(0x0040, 0x0002, "DA", e.ScheduledAt.ToString("yyyyMMdd")),
            Element(0x0040, 0x0003, "TM", e.ScheduledAt.ToString("HHmmss")),
            Element(0x0040, 0x0007, "LO", description),
            Element(0x0040, 0x0009, "SH", accession));
        var item = Join(Tag(0xFFFE, 0xE000), BitConverter.GetBytes(step.Length), step);

        var data = Join(
            Element(0x0008, 0x0005, "CS", "ISO_IR 192"),
            Element(0x0008, 0x0050, "SH", accession),
            Element(0x0010, 0x0010, "PN", name),
            Element(0x0010, 0x0020, "LO", e.PatientCode),
            Element(0x0010, 0x0030, "DA", e.BirthDate.ToString("yyyyMMdd")),
            Element(0x0010, 0x0040, "CS", e.Gender == Gender.Male ? "M" : e.Gender == Gender.Female ? "F" : "O"),
            Element(0x0020, 0x000D, "UI", uid),
            Element(0x0032, 0x1060, "LO", description),
            Sequence(0x0040, 0x0100, item),
            Element(0x0040, 0x1001, "SH", accession));

        var meta = Join(
            Long(0x0002, 0x0001, "OB", new byte[] { 0, 1 }),
            Element(0x0002, 0x0002, "UI", "1.2.276.0.7230010.3.1.0.1"),
            Element(0x0002, 0x0003, "UI", uid),
            Element(0x0002, 0x0010, "UI", "1.2.840.10008.1.2.1"),
            Element(0x0002, 0x0012, "UI", "2.25.80302813137786398554742050926734630921603366648225212145404"));
        var metaLength = Join(Tag(0x0002, 0x0000), "UL"u8.ToArray(), BitConverter.GetBytes((ushort)4), BitConverter.GetBytes(meta.Length));
        return Join(new byte[128], "DICM"u8.ToArray(), metaLength, meta, data);
    }

    private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
    private static byte[] Tag(ushort group, ushort element) => Join(BitConverter.GetBytes(group), BitConverter.GetBytes(element));

    private static byte[] Element(ushort group, ushort element, string vr, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        if (bytes.Length % 2 == 1) bytes = Join(bytes, new[] { (byte)(vr == "UI" ? 0 : ' ') });
        return Join(Tag(group, element), Encoding.ASCII.GetBytes(vr), BitConverter.GetBytes((ushort)bytes.Length), bytes);
    }

    private static byte[] Long(ushort group, ushort element, string vr, byte[] value) =>
        Join(Tag(group, element), Encoding.ASCII.GetBytes(vr), new byte[2], BitConverter.GetBytes(value.Length), value);

    private static byte[] Sequence(ushort group, ushort element, byte[] items) => Long(group, element, "SQ", items);
}

/// <summary>Đồng bộ thư mục worklist với các chỉ định đang chờ (chỉ chạy khi cấu hình His:WorklistPath)</summary>
public class WorklistWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly HisSettings _cfg;
    private readonly ILogger<WorklistWorker> _log;
    public WorklistWorker(IServiceScopeFactory scopes, IOptions<HisSettings> cfg, ILogger<WorklistWorker> log) { _scopes = scopes; _cfg = cfg.Value; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (_cfg.WorklistPath.Length == 0) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
        do
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await SyncAsync(scope.ServiceProvider.GetRequiredService<HisDbContext>(), _cfg.WorklistPath, _cfg.HospitalCode);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { _log.LogError(ex, "Không đồng bộ được worklist DICOM"); }
        }
        while (await timer.WaitForNextTickAsync(stop));
    }

    public static async Task<int> SyncAsync(HisDbContext db, string folder, string hospitalCode)
    {
        Directory.CreateDirectory(folder);
        var items = await db.OrderItems.AsNoTracking()
            .Where(i => (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress)
                && i.ServiceItem!.Group == ServiceGroup.Imaging && i.ServiceOrder!.Encounter!.Status != EncounterStatus.Cancelled
                // Người bệnh thu phí ngoại trú chưa đóng tiền thì chưa đưa lên máy chụp
                && !(i.ServiceOrder.Encounter.Category == PatientCategory.Fee && i.ServiceOrder.Encounter.Type == EncounterType.Outpatient && !i.ServiceOrder.Encounter.IsEmergency
                    && db.Charges.Any(c => c.ServiceOrderItemId == i.Id && !c.IsCancelled && c.PrepaymentId == null)))
            .OrderByDescending(i => i.Id).Take(500)
            .Select(i => new WorklistEntry(i.Id, i.ServiceOrder!.Encounter!.Patient!.Code, i.ServiceOrder.Encounter.Patient.FullName, i.ServiceOrder.Encounter.Patient.DateOfBirth,
                i.ServiceOrder.Encounter.Patient.Gender, i.ServiceItem!.Name, i.ServiceOrder.OrderedAt))
            .ToListAsync();
        var wanted = items.ToDictionary(e => $"his-{DicomWorklist.Accession(e.OrderItemId)}.wl");
        // Chỉ dọn file do HIS tạo
        foreach (var path in Directory.GetFiles(folder, "his-*.wl"))
            if (!wanted.ContainsKey(Path.GetFileName(path))) File.Delete(path);
        foreach (var (file, entry) in wanted)
        {
            var path = Path.Combine(folder, file);
            var bytes = DicomWorklist.Write(entry, hospitalCode);
            if (!File.Exists(path) || !(await File.ReadAllBytesAsync(path)).AsSpan().SequenceEqual(bytes))
                await File.WriteAllBytesAsync(path, bytes);
        }
        return wanted.Count;
    }
}

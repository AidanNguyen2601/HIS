using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

public enum FieldKind { Text, Area, Date, DateTime, Select, Check }

public record FormField(string Key, string Label, FieldKind Kind = FieldKind.Text, bool Required = false, string[]? Options = null);

/// <summary>Định nghĩa một biểu mẫu bệnh án. Chuỗi tiếng Việt cũng là khóa dịch; dữ liệu lưu giữ tiếng Việt.</summary>
public record FormDefinition(string Code, string Title, FormField[] Fields, string? Statement = null, string? Signers = null);

public static class FormCatalog
{
    public static readonly FormDefinition[] All =
    {
        new("CHAMSOC", "Phiếu chăm sóc điều dưỡng", new FormField[]
        {
            new("at", "Thời điểm chăm sóc", FieldKind.DateTime, true),
            new("level", "Cấp chăm sóc", FieldKind.Select, true, new[] { "Cấp I", "Cấp II", "Cấp III" }),
            new("condition", "Diễn biến người bệnh", FieldKind.Area, true),
            new("care", "Chăm sóc đã thực hiện", FieldKind.Area, true),
            new("evaluation", "Đánh giá sau chăm sóc", FieldKind.Area)
        }, Signers: "Điều dưỡng chăm sóc"),
        new("HOICHAN", "Biên bản hội chẩn", new FormField[]
        {
            new("at", "Thời gian hội chẩn", FieldKind.DateTime, true),
            new("chair", "Chủ tọa", Required: true),
            new("secretary", "Thư ký", Required: true),
            new("members", "Thành viên tham gia", FieldKind.Area, true),
            new("summary", "Tóm tắt diễn biến", FieldKind.Area, true),
            new("opinions", "Ý kiến hội chẩn", FieldKind.Area),
            new("conclusion", "Kết luận và hướng xử trí", FieldKind.Area, true)
        }, Signers: "Thư ký;Chủ tọa"),
        new("GAYME", "Phiếu khám trước gây mê", new FormField[]
        {
            new("asa", "Phân loại ASA", FieldKind.Select, true, new[] { "ASA I", "ASA II", "ASA III", "ASA IV", "ASA V" }),
            new("airway", "Đường thở (Mallampati)", FieldKind.Select, true, new[] { "I", "II", "III", "IV" }),
            new("history", "Tiền sử gây mê, bệnh nội khoa", FieldKind.Area, true),
            new("fasting", "Đã nhịn ăn uống đúng quy định", FieldKind.Check),
            new("method", "Phương pháp vô cảm dự kiến", Required: true),
            new("risk", "Nguy cơ và dự phòng", FieldKind.Area)
        }, Signers: "Bác sĩ gây mê"),
        new("CAMDOAN", "Giấy cam đoan chấp thuận phẫu thuật, thủ thuật", new FormField[]
        {
            new("procedure", "Phẫu thuật, thủ thuật", Required: true),
            new("risks", "Nguy cơ, tai biến đã được giải thích", FieldKind.Area, true),
            new("signer", "Người ký cam đoan", Required: true),
            new("relation", "Quan hệ với người bệnh", FieldKind.Select, true, new[] { "Người bệnh", "Cha, mẹ", "Vợ, chồng", "Con", "Người đại diện khác" }),
            new("decision", "Quyết định", FieldKind.Select, true, new[] { "Đồng ý thực hiện", "Không đồng ý thực hiện" })
        }, "Tôi đã được giải thích rõ về tình trạng bệnh, phương pháp điều trị và các tai biến có thể xảy ra.", "Người cam đoan;Bác sĩ giải thích"),
        new("CHUYENVIEN", "Giấy chuyển cơ sở khám bệnh, chữa bệnh", new FormField[]
        {
            new("to", "Cơ sở tiếp nhận", Required: true),
            new("reason", "Lý do chuyển", FieldKind.Select, true, new[] { "Đủ điều kiện chuyển tuyến", "Theo yêu cầu người bệnh" }),
            new("clinical", "Dấu hiệu lâm sàng", FieldKind.Area, true),
            new("results", "Kết quả xét nghiệm, cận lâm sàng", FieldKind.Area),
            new("treatment", "Phương pháp, thủ thuật, thuốc đã dùng", FieldKind.Area, true),
            new("state", "Tình trạng người bệnh lúc chuyển", FieldKind.Area, true),
            new("transport", "Phương tiện vận chuyển"),
            new("escort", "Người đưa đi")
        }, Signers: "Bác sĩ điều trị;Lãnh đạo cơ sở"),
        new("NGHIOM", "Giấy chứng nhận nghỉ việc hưởng BHXH", new FormField[]
        {
            new("workplace", "Đơn vị làm việc", Required: true),
            new("from", "Nghỉ từ ngày", FieldKind.Date, true),
            new("to", "Đến hết ngày", FieldKind.Date, true),
            new("method", "Phương pháp điều trị", FieldKind.Area, true),
            new("parent", "Họ tên cha, mẹ (khi trẻ em ốm)")
        }, Signers: "Người hành nghề;Thủ trưởng đơn vị"),
        new("CHUNGSINH", "Giấy chứng sinh", new FormField[]
        {
            new("born", "Thời điểm sinh", FieldKind.DateTime, true),
            new("sex", "Giới tính con", FieldKind.Select, true, new[] { "Nam", "Nữ", "Chưa xác định" }),
            new("weight", "Cân nặng (gram)", Required: true),
            new("name", "Dự định đặt tên con"),
            new("father", "Họ tên cha"),
            new("midwife", "Người đỡ đẻ", Required: true),
            new("condition", "Tình trạng của con", FieldKind.Area)
        }, Signers: "Người đỡ đẻ;Cha, mẹ hoặc người thân;Thủ trưởng đơn vị"),
        new("TUVONG", "Giấy báo tử", new FormField[]
        {
            new("at", "Thời điểm tử vong", FieldKind.DateTime, true),
            new("cause", "Nguyên nhân tử vong", FieldKind.Area, true),
            new("icd", "Mã ICD-10 nguyên nhân chính", Required: true),
            new("relative", "Người nhận giấy báo tử")
        }, Signers: "Người nhận;Bác sĩ;Thủ trưởng đơn vị"),
        new("ADR", "Báo cáo phản ứng có hại của thuốc (ADR)", new FormField[]
        {
            new("drug", "Thuốc nghi ngờ", Required: true),
            new("lot", "Số lô"),
            new("onset", "Thời điểm xuất hiện phản ứng", FieldKind.DateTime, true),
            new("reaction", "Mô tả phản ứng", FieldKind.Area, true),
            new("severity", "Mức độ", FieldKind.Select, true, new[] { "Không nghiêm trọng", "Nhập viện hoặc kéo dài nằm viện", "Đe dọa tính mạng", "Tử vong" }),
            new("action", "Xử trí", FieldKind.Area, true),
            new("outcome", "Kết quả", FieldKind.Select, false, new[] { "Đang hồi phục", "Đã hồi phục", "Chưa hồi phục", "Di chứng", "Không rõ" })
        }, Signers: "Người báo cáo")
    };

    public static FormDefinition? Find(string? code) => All.FirstOrDefault(f => f.Code == code);
}

public class ClinicalFormService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public ClinicalFormService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    public static Dictionary<string, string> Values(ClinicalForm form) => JsonSerializer.Deserialize<Dictionary<string, string>>(form.DataJson)!;

    public async Task<ClinicalForm> SaveAsync(int encounterId, int formId, string? type, IReadOnlyDictionary<string, string?> input)
    {
        var enc = await _db.Encounters.FindAsync(encounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (enc.Status == EncounterStatus.Cancelled) throw new BusinessException(L("Hồ sơ đã hủy."));
        ClinicalForm? form = null;
        if (formId > 0)
        {
            form = await _db.ClinicalForms.FirstOrDefaultAsync(f => f.Id == formId && f.EncounterId == encounterId) ?? throw new BusinessException(L("Không tìm thấy biểu mẫu."));
            if (form.IsCancelled) throw new BusinessException(L("Biểu mẫu đã hủy."));
            type = form.Type;
        }
        var def = FormCatalog.Find(type) ?? throw new BusinessException(L("Loại biểu mẫu không hợp lệ."));
        var values = new Dictionary<string, string>();
        foreach (var field in def.Fields)
        {
            var value = (input.GetValueOrDefault(field.Key) ?? "").Trim();
            if (field.Kind == FieldKind.Check) value = value.Length > 0 && value != "false" ? "Có" : "";
            if (field.Required && value.Length == 0) throw new BusinessException(L("Nhập \"{0}\".", L(field.Label)));
            if (value.Length > 4000) throw new BusinessException(L("\"{0}\" dài quá 4000 ký tự.", L(field.Label)));
            if (value.Length > 0 && field.Kind == FieldKind.Select && !field.Options!.Contains(value)) throw new BusinessException(L("\"{0}\" không hợp lệ.", L(field.Label)));
            if (value.Length > 0 && field.Kind is FieldKind.Date or FieldKind.DateTime && !DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out _))
                throw new BusinessException(L("\"{0}\" không hợp lệ.", L(field.Label)));
            values[field.Key] = value;
        }
        if (def.Code == "NGHIOM" && string.CompareOrdinal(values["to"], values["from"]) < 0) throw new BusinessException(L("Ngày kết thúc nghỉ phải từ ngày bắt đầu trở đi."));

        var json = JsonSerializer.Serialize(values);
        if (form == null)
        {
            var now = DateTime.Now;
            form = new ClinicalForm
            {
                Number = await DocNumbers.NextAsync(_db, _db.ClinicalForms.Select(f => f.Number), "BM", now),
                EncounterId = encounterId, Type = def.Code, CreatedAt = now, CreatedById = _me.Id, DataJson = json
            };
            _db.ClinicalForms.Add(form);
        }
        else { form.DataJson = json; form.UpdatedAt = DateTime.Now; }
        await _db.SaveChangesAsync();
        await _audit.LogAsync(formId > 0 ? "Sửa biểu mẫu bệnh án" : "Lập biểu mẫu bệnh án", "ClinicalForm", form.Id, enc.PatientId, $"{form.Number} – {def.Title}");
        return form;
    }

    public async Task CancelAsync(ClinicalForm form, string? reason)
    {
        if (form.IsCancelled) throw new BusinessException(L("Biểu mẫu đã hủy."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy."));
        form.IsCancelled = true; form.CancelReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy biểu mẫu bệnh án", "ClinicalForm", form.Id, null, $"{form.Number} – {form.CancelReason}");
    }
}

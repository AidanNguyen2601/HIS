using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

public enum FieldKind { Text, Area, Date, DateTime, Select, Check }

public record FormField(string Key, string Label, FieldKind Kind = FieldKind.Text, bool Required = false, string[]? Options = null);

/// <summary>Định nghĩa một biểu mẫu bệnh án. Chuỗi tiếng Việt cũng là khóa dịch; dữ liệu lưu giữ tiếng Việt.</summary>
public record FormDefinition(string Code, string Title, FormField[] Fields, string? Statement = null, string? Signers = null)
{
    /// <summary>Văn bản chứa mẫu chính thức; có giá trị thì in bằng view _Print{Code}. Để trống là mẫu nội bộ.</summary>
    public string? Source { get; init; }
    /// <summary>Chuyên khoa để nhóm trên màn hình lập biểu mẫu; để trống là biểu mẫu chung</summary>
    public string? Specialty { get; init; }
}

/// <summary>Dữ liệu cho bản in theo mẫu chính thức</summary>
public record FormPrint(ClinicalForm Form, Encounter Encounter, Dictionary<string, string> Values)
{
    public Patient Patient => Encounter.Patient!;
    public string V(string key) => Values.GetValueOrDefault(key, "");
    public bool Is(string key) => V(key).Length > 0;
    public DateTime? D(string key) => DateTime.TryParse(V(key), System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : null;
    public DateTime SignedOn => Form.UpdatedAt ?? Form.CreatedAt;

    /// <summary>"giờ … phút, ngày … tháng … năm …"; thiếu dữ liệu thì để chấm cho ghi tay</summary>
    public static string LongTime(DateTime? d) => d == null ? "…… giờ …… phút, ngày …… tháng …… năm ……" : $"{d:HH} giờ {d:mm} phút, ngày {d:dd} tháng {d:MM} năm {d:yyyy}";
    public static string LongDate(DateTime? d) => d == null ? "ngày …… tháng …… năm ……" : $"ngày {d:dd} tháng {d:MM} năm {d:yyyy}";
    public static string Box(bool on) => on ? "☒" : "☐";
}

public static class FormCatalog
{
    public const string LeaveDefault = "Tối đa 30 ngày";
    public const string LeavePregnancy = "Sảy thai, phá thai, thai chết, thai ngoài tử cung từ 13 tuần: tối đa 50 ngày";
    public const string LeaveTuberculosis = "Điều trị lao theo chương trình chống lao: tối đa 180 ngày";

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
            new("conclusion", "Kết luận và hướng xử trí", FieldKind.Area, true),
            new("mode", "Hình thức hội chẩn"),
            new("next", "Hướng điều trị tiếp", FieldKind.Area)
        }, Signers: "Thư ký;Chủ tọa") { Source = "Trích biên bản hội chẩn (MS 27/BV-02), Phụ lục XXIX, Thông tư 32/2023/TT-BYT" },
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
            new("decision", "Quyết định", FieldKind.Select, true, new[] { "Đồng ý thực hiện", "Không đồng ý thực hiện" }),
            new("surgeon", "Bác sĩ phẫu thuật, thủ thuật"),
            new("anesthetist", "Bác sĩ gây mê hồi sức"),
            new("kind", "Phương pháp phẫu thuật, thủ thuật dự kiến", FieldKind.Select, false, new[] { "Phẫu thuật mở", "Phẫu thuật nội soi", "Thủ thuật" }),
            new("anesthesia", "Phương pháp gây mê hồi sức dự kiến", FieldKind.Select, false,
                new[] { "Mê nội khí quản", "Mê mask thanh quản", "Mê tĩnh mạch", "Tê tủy sống", "Tê ngoài màng cứng", "Tê đám rối thần kinh", "Tiền mê + tê tại chỗ", "Khác" }),
            new("alternatives", "Phương pháp điều trị khác ngoài phẫu thuật, thủ thuật", FieldKind.Area)
        }, "Tôi đã được giải thích rõ về tình trạng bệnh, phương pháp điều trị và các tai biến có thể xảy ra.", "Người cam đoan;Bác sĩ giải thích")
        { Source = "Mẫu 01/BV2, Phụ lục XXIX, Thông tư 32/2023/TT-BYT" },
        new("CHUYENVIEN", "Giấy chuyển cơ sở khám bệnh, chữa bệnh", new FormField[]
        {
            new("to", "Cơ sở tiếp nhận", Required: true),
            new("reason", "Lý do chuyển", FieldKind.Select, true, new[] { "Đủ điều kiện chuyển tuyến", "Theo yêu cầu người bệnh" }),
            new("clinical", "Dấu hiệu lâm sàng", FieldKind.Area, true),
            new("results", "Kết quả xét nghiệm, cận lâm sàng", FieldKind.Area),
            new("treatment", "Phương pháp, thủ thuật, thuốc đã dùng", FieldKind.Area, true),
            new("state", "Tình trạng người bệnh lúc chuyển", FieldKind.Area, true),
            new("transport", "Phương tiện vận chuyển"),
            new("escort", "Người đưa đi"),
            new("basis", "Căn cứ đủ điều kiện", FieldKind.Select, false, new[] { "Phù hợp quy định chuyển cấp chuyên môn kỹ thuật", "Không phù hợp khả năng đáp ứng của cơ sở" }),
            new("direction", "Hướng điều trị", FieldKind.Area),
            new("movedAt", "Thời điểm chuyển", FieldKind.DateTime),
            new("year", "Phiếu có giá trị trong 01 năm", FieldKind.Check)
        }, Signers: "Bác sĩ điều trị;Lãnh đạo cơ sở") { Source = "Phụ lục VI, Thông tư 01/2025/TT-BYT" },
        new("NGHIOM", "Giấy chứng nhận nghỉ việc hưởng BHXH", new FormField[]
        {
            new("workplace", "Đơn vị làm việc", Required: true),
            new("from", "Nghỉ từ ngày", FieldKind.Date, true),
            new("to", "Đến hết ngày", FieldKind.Date, true),
            new("method", "Phương pháp điều trị", FieldKind.Area, true),
            new("father", "Họ tên cha (trẻ dưới 7 tuổi)"),
            new("mother", "Họ tên mẹ (trẻ dưới 7 tuổi)"),
            new("limit", "Giới hạn số ngày nghỉ một lần cấp", FieldKind.Select, false, new[] { LeaveDefault, LeavePregnancy, LeaveTuberculosis }),
            new("reissue", "Cấp lại", FieldKind.Check)
        }, Signers: "Người hành nghề;Thủ trưởng đơn vị") { Source = "Mẫu số 07, Phụ lục II, Thông tư 25/2025/TT-BYT" },
        new("CHUNGSINH", "Giấy chứng sinh", new FormField[]
        {
            new("born", "Thời điểm sinh", FieldKind.DateTime, true),
            new("sex", "Giới tính con", FieldKind.Select, true, new[] { "Nam", "Nữ", "Chưa xác định" }),
            new("weight", "Cân nặng (gram)", Required: true),
            new("name", "Dự định đặt tên con"),
            new("father", "Họ tên cha"),
            new("midwife", "Người đỡ đẻ", Required: true),
            new("condition", "Tình trạng của con", FieldKind.Area),
            new("count", "Số con trong lần sinh này", Required: true),
            new("place", "Nơi sinh (để trống nếu sinh tại cơ sở)"),
            new("reissue", "Cấp lại", FieldKind.Check)
        }, Signers: "Người đỡ đẻ;Cha, mẹ hoặc người thân;Thủ trưởng đơn vị") { Source = "Mẫu số 01, Phụ lục I, Thông tư 22/2025/TT-BYT (đối chiếu từ nguồn thứ cấp)" },
        new("TUVONG", "Giấy báo tử", new FormField[]
        {
            new("at", "Thời điểm tử vong", FieldKind.DateTime, true),
            new("cause", "Nguyên nhân tử vong", FieldKind.Area, true),
            new("icd", "Mã ICD-10 nguyên nhân chính", Required: true),
            new("relative", "Người nhận giấy báo tử"),
            new("book", "Quyển số"),
            new("idDate", "Ngày cấp giấy tờ tùy thân", FieldKind.Date),
            new("idPlace", "Nơi cấp giấy tờ tùy thân"),
            new("onway", "Tử vong khi đang trên đường đi cấp cứu", FieldKind.Check),
            new("reissue", "Cấp lại", FieldKind.Check)
        }, Signers: "Người nhận;Bác sĩ;Thủ trưởng đơn vị") { Source = "Mẫu số 05, Phụ lục II, Thông tư 25/2025/TT-BYT" },
        new("ADR", "Báo cáo phản ứng có hại của thuốc (ADR)", new FormField[]
        {
            new("drug", "Thuốc nghi ngờ", Required: true),
            new("lot", "Số lô"),
            new("onset", "Thời điểm xuất hiện phản ứng", FieldKind.DateTime, true),
            new("reaction", "Mô tả phản ứng", FieldKind.Area, true),
            new("severity", "Mức độ", FieldKind.Select, true, new[] { "Không nghiêm trọng", "Nhập viện hoặc kéo dài nằm viện", "Đe dọa tính mạng", "Tử vong" }),
            new("action", "Xử trí", FieldKind.Area, true),
            new("outcome", "Kết quả", FieldKind.Select, false, new[] { "Đang hồi phục", "Đã hồi phục", "Chưa hồi phục", "Di chứng", "Không rõ" })
        }, Signers: "Người báo cáo"),

        // ---------------- Biểu mẫu chuyên khoa mức cơ bản (mẫu nội bộ)
        new("KHAMTHAI", "Phiếu khám thai", new FormField[]
        {
            new("at", "Thời điểm khám", FieldKind.DateTime, true),
            new("lmp", "Ngày đầu kỳ kinh cuối", FieldKind.Date),
            new("weeks", "Tuổi thai (tuần)", Required: true),
            new("para", "Tiền sử sản khoa (PARA)"),
            new("weight", "Cân nặng mẹ (kg)"),
            new("pressure", "Huyết áp (mmHg)", Required: true),
            new("fundus", "Chiều cao tử cung (cm)"),
            new("girth", "Vòng bụng (cm)"),
            new("fhr", "Nhịp tim thai (lần/phút)"),
            new("risk", "Phân loại nguy cơ thai", FieldKind.Select, true, new[] { "Nguy cơ thấp", "Nguy cơ cao" }),
            new("findings", "Nhận định", FieldKind.Area, true),
            new("plan", "Dặn dò, hẹn khám lại", FieldKind.Area)
        }, Signers: "Người khám") { Specialty = "Sản phụ khoa" },
        new("CHUYENDA", "Phiếu theo dõi chuyển dạ", new FormField[]
        {
            new("at", "Thời điểm theo dõi", FieldKind.DateTime, true),
            new("contractions", "Cơn co tử cung (số cơn/10 phút, độ dài)", Required: true),
            new("dilation", "Độ mở cổ tử cung (cm)", Required: true),
            new("descent", "Độ lọt của ngôi"),
            new("fhr", "Nhịp tim thai (lần/phút)", Required: true),
            new("membranes", "Tình trạng ối", FieldKind.Select, false, new[] { "Còn", "Vỡ, nước ối trong", "Vỡ, nước ối xanh", "Vỡ, nước ối lẫn máu" }),
            new("pulse", "Mạch, huyết áp, nhiệt độ mẹ"),
            new("action", "Xử trí", FieldKind.Area)
        }, Signers: "Người theo dõi") { Specialty = "Sản phụ khoa" },
        new("KHAMNHI", "Phiếu khám nhi, đánh giá tăng trưởng", new FormField[]
        {
            new("weight", "Cân nặng (kg)", Required: true),
            new("height", "Chiều dài / chiều cao (cm)", Required: true),
            new("head", "Vòng đầu (cm)"),
            new("feeding", "Nuôi dưỡng"),
            new("development", "Phát triển tâm thần, vận động", FieldKind.Area),
            new("vaccines", "Tiền sử tiêm chủng"),
            new("nutrition", "Đánh giá tăng trưởng", FieldKind.Select, true, new[] { "Bình thường", "Suy dinh dưỡng nhẹ cân", "Suy dinh dưỡng thấp còi", "Suy dinh dưỡng gầy còm", "Thừa cân, béo phì" }),
            new("findings", "Nhận định và hướng xử trí", FieldKind.Area, true)
        }, Signers: "Bác sĩ khám") { Specialty = "Nhi khoa" },
        new("YHCT", "Phiếu khám y học cổ truyền", new FormField[]
        {
            new("looking", "Vọng chẩn (nhìn)", FieldKind.Area, true),
            new("listening", "Văn chẩn (nghe, ngửi)", FieldKind.Area),
            new("asking", "Vấn chẩn (hỏi)", FieldKind.Area, true),
            new("touching", "Thiết chẩn (bắt mạch, sờ nắn)", FieldKind.Area, true),
            new("pattern", "Chẩn đoán y học cổ truyền (bát cương, tạng phủ, thể bệnh)", FieldKind.Area, true),
            new("method", "Pháp điều trị", Required: true),
            new("treatment", "Phương dược, phương pháp không dùng thuốc", FieldKind.Area, true)
        }, Signers: "Bác sĩ y học cổ truyền") { Specialty = "Y học cổ truyền" },
        new("RHM", "Phiếu khám răng hàm mặt", new FormField[]
        {
            new("chart", "Sơ đồ răng (số răng theo FDI và tình trạng)", FieldKind.Area, true),
            new("gum", "Tình trạng nha chu"),
            new("occlusion", "Khớp cắn"),
            new("mucosa", "Niêm mạc miệng, phần mềm"),
            new("diagnosis", "Chẩn đoán", Required: true),
            new("procedure", "Thủ thuật đã thực hiện", FieldKind.Area),
            new("plan", "Kế hoạch điều trị", FieldKind.Area)
        }, Signers: "Bác sĩ răng hàm mặt") { Specialty = "Răng hàm mặt" },
        new("DINHDUONG", "Phiếu đánh giá dinh dưỡng", new FormField[]
        {
            new("weight", "Cân nặng (kg)", Required: true),
            new("height", "Chiều dài / chiều cao (cm)", Required: true),
            new("loss", "Sụt cân trong 3 tháng (%)"),
            new("intake", "Lượng ăn so với bình thường", FieldKind.Select, true, new[] { "Bình thường", "Giảm", "Ăn rất ít hoặc không ăn được" }),
            new("risk", "Nguy cơ suy dinh dưỡng", FieldKind.Select, true, new[] { "Không nguy cơ", "Nguy cơ vừa", "Nguy cơ cao" }),
            new("diet", "Chế độ ăn chỉ định", Required: true),
            new("note", "Can thiệp, theo dõi", FieldKind.Area)
        }, Signers: "Người đánh giá") { Specialty = "Dinh dưỡng" },
        new("NKBV", "Phiếu giám sát nhiễm khuẩn bệnh viện", new FormField[]
        {
            new("onset", "Ngày khởi phát", FieldKind.Date, true),
            new("kind", "Loại nhiễm khuẩn", FieldKind.Select, true, new[] { "Viêm phổi liên quan thở máy", "Nhiễm khuẩn huyết liên quan ống thông mạch máu", "Nhiễm khuẩn tiết niệu liên quan ống thông tiểu", "Nhiễm khuẩn vết mổ", "Viêm phổi bệnh viện", "Khác" }),
            new("device", "Thủ thuật, dụng cụ xâm lấn liên quan"),
            new("organism", "Tác nhân, kháng sinh đồ", FieldKind.Area),
            new("isolation", "Đã áp dụng phòng ngừa cách ly", FieldKind.Check),
            new("action", "Biện pháp xử lý", FieldKind.Area, true),
            new("outcome", "Kết quả", FieldKind.Select, false, new[] { "Đang hồi phục", "Đã hồi phục", "Chưa hồi phục", "Di chứng", "Tử vong" })
        }, Signers: "Người giám sát") { Specialty = "Kiểm soát nhiễm khuẩn" },
        new("TUVANXA", "Phiếu tư vấn, khám chữa bệnh từ xa", new FormField[]
        {
            new("at", "Thời gian hội chẩn", FieldKind.DateTime, true),
            new("partner", "Cơ sở, chuyên gia tư vấn", Required: true),
            new("link", "Đường dẫn phòng họp trực tuyến"),
            new("consent", "Người bệnh hoặc người đại diện đồng ý", FieldKind.Check),
            new("summary", "Tóm tắt diễn biến", FieldKind.Area, true),
            new("advice", "Ý kiến tư vấn", FieldKind.Area),
            new("conclusion", "Kết luận và hướng xử trí", FieldKind.Area, true)
        }, Signers: "Bác sĩ điều trị") { Specialty = "Khám từ xa" }
    };

    public static FormDefinition? Find(string? code) => All.FirstOrDefault(f => f.Code == code);
}

public class ClinicalFormService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    private readonly HisSettings _his;
    public ClinicalFormService(HisDbContext db, CurrentUser me, AuditService audit, IOptions<HisSettings> his) { _db = db; _me = me; _audit = audit; _his = his.Value; }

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
        if (def.Code is "CHUNGSINH" or "KHAMTHAI" or "CHUYENDA"
            && !await _db.Patients.AnyAsync(p => p.Id == enc.PatientId && p.Gender == Gender.Female))
            throw new BusinessException(L("Biểu mẫu sản khoa chỉ lập cho người bệnh nữ."));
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
        if (def.Code == "NGHIOM")
        {
            if (string.CompareOrdinal(values["to"], values["from"]) < 0) throw new BusinessException(L("Ngày kết thúc nghỉ phải từ ngày bắt đầu trở đi."));
            var days = LeaveDays(values);
            var max = values["limit"] switch { FormCatalog.LeavePregnancy => 50, FormCatalog.LeaveTuberculosis => 180, _ => 30 };
            if (days > max) throw new BusinessException(L("Số ngày nghỉ {0} vượt tối đa {1} ngày cho một lần cấp.", days, max));
        }
        if (def.Code == "CHUNGSINH")
        {
            // Mã giấy chứng sinh: XXXXX.GCS.ZZZZZ.YY, cấp một lần và giữ nguyên khi sửa
            var code = form == null ? null : Values(form).GetValueOrDefault("gcs");
            if (string.IsNullOrEmpty(code))
            {
                await _db.LockAsync("number:gcs");
                var year = new DateTime(DateTime.Today.Year, 1, 1);
                var order = await _db.ClinicalForms.CountAsync(f => f.Type == "CHUNGSINH" && f.CreatedAt >= year) + 1;
                code = $"{order:00000}.GCS.{_his.HospitalCode}.{year:yy}";
            }
            values["gcs"] = code;
        }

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

    /// <summary>Số ngày nghỉ tính cả ngày đầu và ngày cuối</summary>
    public static int LeaveDays(IReadOnlyDictionary<string, string> values) =>
        DateTime.TryParse(values.GetValueOrDefault("from"), System.Globalization.CultureInfo.InvariantCulture, out var from)
        && DateTime.TryParse(values.GetValueOrDefault("to"), System.Globalization.CultureInfo.InvariantCulture, out var to) ? (to - from).Days + 1 : 0;

    public async Task CancelAsync(ClinicalForm form, string? reason)
    {
        if (form.IsCancelled) throw new BusinessException(L("Biểu mẫu đã hủy."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do hủy."));
        form.IsCancelled = true; form.CancelReason = reason.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Hủy biểu mẫu bệnh án", "ClinicalForm", form.Id, null, $"{form.Number} – {form.CancelReason}");
    }
}

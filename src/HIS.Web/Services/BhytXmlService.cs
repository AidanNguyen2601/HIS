using static HIS.Web.Infrastructure.Lang;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

/// <summary>
/// Xuất dữ liệu đầu ra phục vụ giám định BHYT theo QĐ 130/QĐ-BYT (sửa đổi bởi QĐ 4750, 3176 và 1931/QĐ-BYT):
/// mỗi hồ sơ (MA_LK) gồm XML1 tổng hợp, XML2 thuốc, XML3 dịch vụ kỹ thuật, XML4 kết quả cận lâm sàng, XML5 diễn biến lâm sàng;
/// nội dung từng file mã hóa base64 trong NOIDUNGFILE của tệp GIAMDINHHS.
/// LƯU Ý: Danh sách trường ở đây là tập con thường dùng – cần đối chiếu đặc tả kỹ thuật hiện hành của cổng giám định trước khi gửi thật.
/// </summary>
public record XmlIssue(int EncounterId, string Number, string PatientName, string Message, bool IsError);

public class BhytXmlService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    private readonly SigningService? _signing;
    public BhytXmlService(HisDbContext db, CurrentUser me, AuditService audit, IOptions<HisSettings> cfg, SigningService? signing = null)
    { _db = db; _me = me; _audit = audit; _cfg = cfg.Value; _signing = signing; }

    /// <summary>Soát lỗi trước khi lập lô. Lỗi (Error) chặn lập lô; cảnh báo chỉ để rà soát.</summary>
    public async Task<List<XmlIssue>> ValidateAsync(int year, int month)
    {
        var list = await Eligible(year, month).Include(e => e.Patient).Include(e => e.Doctor).OrderBy(e => e.Number).AsNoTracking().ToListAsync();
        var ids = list.Select(e => e.Id).ToList();
        var charges = await _db.Charges.Include(c => c.Drug).Include(c => c.Doctor).Where(c => ids.Contains(c.EncounterId) && !c.IsCancelled).AsNoTracking().ToListAsync();
        var issues = new List<XmlIssue>();
        foreach (var e in list)
        {
            void Add(string message, bool error) => issues.Add(new XmlIssue(e.Id, e.Number, e.Patient!.FullName, message, error));
            if (EthnicGroups.ForXml(e.Patient!).Problem is { } problem) Add(problem, true);
            if (!BhytCard.IsValidFormat(e.CardNo)) Add(L("Số thẻ BHYT không đúng định dạng 15 ký tự"), true);
            if (e.MainIcdId == null) Add(L("Chưa có chẩn đoán chính"), true);
            var own = charges.Where(c => c.EncounterId == e.Id).ToList();
            if (own.Count == 0) Add(L("Không có dòng chi phí"), true);
            if (e.CardTo < e.ReceivedAt.Date) Add(L("Thẻ hết hạn trước ngày vào"), false);
            foreach (var name in own.Select(c => c.Doctor).Append(e.Doctor).Where(d => d != null && string.IsNullOrWhiteSpace(d.PractitionerCode)).Select(d => d!.FullName).Distinct())
                Add(L("{0} chưa có mã chứng chỉ hành nghề", name), false);
            foreach (var drug in own.Where(c => c.Source == ChargeSource.Drug && c.IsBhytCovered && string.IsNullOrWhiteSpace(c.Drug?.RegistrationNo)).Select(c => c.Name).Distinct())
                Add(L("Thuốc {0} thiếu số đăng ký", drug), false);
        }
        return issues;
    }

    private static string D12(DateTime? d) => d?.ToString("yyyyMMddHHmm") ?? "";
    private static string D8(DateTime? d) => d?.ToString("yyyyMMdd") ?? "";
    private static string N(decimal v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Hồ sơ BHYT đã quyết toán trong tháng, chưa vào lô nào</summary>
    public IQueryable<Encounter> Eligible(int year, int month)
    {
        var from = new DateTime(year, month, 1);
        var to = from.AddMonths(1);
        return _db.Encounters.Where(e => e.Category == PatientCategory.Bhyt && e.Status == EncounterStatus.Settled && e.BhytBatchId == null
                                         && e.SettledAt >= from && e.SettledAt < to);
    }

    public async Task<BhytBatch> CreateBatchAsync(int year, int month)
    {
        if (month is < 1 or > 12 || year < 2020) throw new BusinessException(L("Kỳ quyết toán không hợp lệ."));
        var ids = await Eligible(year, month).OrderBy(e => e.SettledAt).Select(e => e.Id).ToListAsync();
        if (!ids.Any()) throw new BusinessException(L("Không có hồ sơ BHYT đã thanh toán chưa gửi trong tháng {0:00}/{1}.", month, year));
        var now = DateTime.Now;
        var batch = new BhytBatch
        {
            Number = await DocNumbers.NextAsync(_db, _db.BhytBatches.Select(b => b.Number), "GD", now), Year = year, Month = month, CreatedAt = now, CreatedById = _me.Id
        };
        var errors = (await ValidateAsync(year, month)).Where(i => i.IsError).ToList();
        if (errors.Count > 0)
            throw new BusinessException(L("Chưa lập được lô: {0} hồ sơ cần sửa thông tin hành chính. ", errors.Select(i => i.EncounterId).Distinct().Count())
                + string.Join("; ", errors.Take(10).Select(i => $"{i.Number} {i.PatientName}: {i.Message}")) + (errors.Count > 10 ? "; …" : "."));
        var hoSo = new List<XElement>();
        var bedCodes = await _db.Beds.ToDictionaryAsync(b => b.Id, b => b.Code);
        foreach (var id in ids)
        {
            var e = await LoadAsync(id);
            hoSo.Add(BuildHoSo(e, year, month, bedCodes));
            batch.RecordCount++; batch.TotalCost += e.TotalCost; batch.TotalInsurance += e.InsurancePays;
        }

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XElement("GIAMDINHHS",
                new XElement("THONGTINDONVI", new XElement("MACSKCB", _cfg.HospitalCode)),
                new XElement("THONGTINHOSO",
                    new XElement("NGAYLAP", now.ToString("yyyyMMdd")),
                    new XElement("SOLUONGHOSO", ids.Count),
                    new XElement("DANHSACHHOSO", hoSo))));
        batch.Xml = doc.Declaration + Environment.NewLine + doc.Root;
        // Đã cấu hình chứng thư thì ký số toàn tệp, chữ ký nằm trong CHUKYDONVI
        if (_signing?.Enabled == true) batch.Xml = _signing.SignXml(batch.Xml, "CHUKYDONVI");
        batch.FileName = $"GIAMDINHHS_{_cfg.HospitalCode}_{year}{month:00}_{batch.Number}.xml";
        _db.BhytBatches.Add(batch);
        await _db.SaveChangesAsync();
        foreach (var e in await _db.Encounters.Where(e => ids.Contains(e.Id)).ToListAsync()) e.BhytBatchId = batch.Id;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Tạo lô XML BHYT", "BhytBatch", batch.Id, null, $"{batch.Number} – {batch.RecordCount} hồ sơ – {month:00}/{year}");
        return batch;
    }

    /// <summary>Gỡ lô (khi cổng giám định từ chối / cần lập lại): hồ sơ trở về trạng thái chưa gửi</summary>
    public async Task DeleteBatchAsync(BhytBatch batch)
    {
        foreach (var e in await _db.Encounters.Where(e => e.BhytBatchId == batch.Id).ToListAsync()) e.BhytBatchId = null;
        _db.BhytBatches.Remove(batch);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Gỡ lô XML BHYT", "BhytBatch", batch.Id, null, batch.Number);
    }

    private async Task<Encounter> LoadAsync(int id) =>
        await _db.Encounters.AsSplitQuery()
            .Include(e => e.Patient).Include(e => e.MainIcd).Include(e => e.Department).Include(e => e.Doctor)
            .Include(e => e.Charges).ThenInclude(c => c.Department)
            .Include(e => e.Charges).ThenInclude(c => c.Doctor)
            .Include(e => e.Charges).ThenInclude(c => c.ServiceItem)
            .Include(e => e.Charges).ThenInclude(c => c.Drug)
            .Include(e => e.ServiceOrders).ThenInclude(o => o.Items).ThenInclude(i => i.ServiceItem)
            .Include(e => e.ServiceOrders).ThenInclude(o => o.Items).ThenInclude(i => i.Results).ThenInclude(r => r.LabParameter)
            .Include(e => e.ServiceOrders).ThenInclude(o => o.Items).ThenInclude(i => i.ApprovedBy)
            .Include(e => e.Prescriptions).ThenInclude(p => p.Items)
            .Include(e => e.TreatmentNotes).ThenInclude(n => n.Doctor)
            .Include(e => e.Vitals)
            .FirstAsync(e => e.Id == id);

    private XElement File(string type, XElement content)
    {
        var bytes = Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?>" + content);
        return new XElement("FILEHOSO", new XElement("LOAIHOSO", type), new XElement("NOIDUNGFILE", Convert.ToBase64String(bytes)));
    }

    public XElement BuildHoSo(Encounter e, int year, int month, IReadOnlyDictionary<int, string> bedCodes)
    {
        var p = e.Patient!;
        var (ethnicity, nationality, _) = EthnicGroups.ForXml(p);
        var charges = e.Charges.Where(c => !c.IsCancelled).ToList();
        var drugs = charges.Where(c => c.Source == ChargeSource.Drug).ToList();
        var services = charges.Where(c => c.Source != ChargeSource.Drug).ToList();
        var lastVital = e.Vitals.OrderByDescending(v => v.MeasuredAt).FirstOrDefault(v => v.Weight != null);
        var dsDauRa = string.Join(";", new[] { e.MainIcd?.Code }.Concat((e.SecondaryIcds ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)).Where(x => !string.IsNullOrEmpty(x)));

        var xml1 = new XElement("TONG_HOP",
            new XElement("MA_LK", e.Number), new XElement("STT", 1), new XElement("MA_BN", p.Code), new XElement("HO_TEN", p.FullName),
            new XElement("SO_CCCD", p.IdentityNo ?? ""), new XElement("NGAY_SINH", D12(p.DateOfBirth)), new XElement("GIOI_TINH", (int)p.Gender),
            new XElement("MA_QUOCTICH", nationality), new XElement("MA_DANTOC", ethnicity), new XElement("MA_NGHE_NGHIEP", ""),
            new XElement("DIA_CHI", p.Address ?? ""), new XElement("DIEN_THOAI", p.Phone ?? ""),
            new XElement("MA_THE_BHYT", e.CardNo ?? ""), new XElement("MA_DKBD", e.CardFacility ?? ""),
            new XElement("GT_THE_TU", D8(e.CardFrom)), new XElement("GT_THE_DEN", D8(e.CardTo)),
            new XElement("LY_DO_VV", e.Reason ?? ""), new XElement("CHAN_DOAN_VAO", e.DiagnosisText ?? e.MainIcd?.Name ?? ""),
            new XElement("CHAN_DOAN_RV", e.DiagnosisText ?? e.MainIcd?.Name ?? ""), new XElement("MA_BENH_CHINH", e.MainIcd?.Code ?? ""),
            new XElement("MA_BENH_KT", e.SecondaryIcds ?? ""), new XElement("MA_BENH_YHCT", ""),
            new XElement("MA_DOITUONG_KCB", e.IsEmergency ? "2" : e.IsRightRoute ? "1.1" : "3"),
            new XElement("MA_NOI_DI", e.ReferralFrom ?? ""), new XElement("MA_NOI_DEN", e.TransferTo ?? ""),
            new XElement("NGAY_VAO", D12(e.ReceivedAt)), new XElement("NGAY_VAO_NOI_TRU", D12(e.AdmittedAt)), new XElement("NGAY_RA", D12(e.EndedAt)),
            new XElement("SO_NGAY_DTRI", e.TreatmentDays), new XElement("PP_DIEU_TRI", e.TreatmentMethod ?? ""),
            new XElement("KET_QUA_DTRI", e.Result.HasValue ? (int)e.Result.Value : 1), new XElement("MA_LOAI_RV", e.DischargeType.HasValue ? (int)e.DischargeType.Value : 1),
            new XElement("GHI_CHU", e.Advice ?? ""), new XElement("NGAY_TTOAN", D12(e.SettledAt)),
            new XElement("T_THUOC", N(drugs.Sum(c => c.Amount))), new XElement("T_VTYT", N(charges.Where(c => c.XmlGroup == 10).Sum(c => c.Amount))),
            new XElement("T_TONGCHI_BV", N(e.TotalCost)), new XElement("T_TONGCHI_BH", N(e.BhytCost)),
            new XElement("T_BNTT", N(e.PatientSelfPay)), new XElement("T_BNCCT", N(e.PatientCoPay)),
            new XElement("T_BHTT", N(e.InsurancePays)), new XElement("T_NGUONKHAC", 0), new XElement("T_BHTT_GDV", 0),
            new XElement("NAM_QT", year), new XElement("THANG_QT", month.ToString("00")),
            new XElement("MA_LOAI_KCB", ((int)e.Type).ToString("00")), new XElement("MA_KHOA", e.Department?.Code ?? ""),
            new XElement("MA_CSKCB", _cfg.HospitalCode), new XElement("MA_KHUVUC", ""),
            new XElement("CAN_NANG", lastVital?.Weight is decimal w ? N(w) : ""), new XElement("DS_CHAN_DOAN", dsDauRa));

        var stt = 0;
        var xml2 = new XElement("CHITIEU_CHITIET_THUOC", new XElement("DSACH_CHI_TIET_THUOC", drugs.Select(c => new XElement("CHI_TIET_THUOC",
            new XElement("MA_LK", e.Number), new XElement("STT", ++stt), new XElement("MA_THUOC", c.Drug?.Code ?? ""), new XElement("MA_NHOM", c.XmlGroup),
            new XElement("TEN_THUOC", c.Drug?.Name ?? c.Name), new XElement("DON_VI_TINH", c.Unit), new XElement("HAM_LUONG", c.Drug?.Strength ?? ""),
            new XElement("DUONG_DUNG", c.Drug?.Route ?? ""), new XElement("LIEU_DUNG", e.Prescriptions.SelectMany(x => x.Items).FirstOrDefault(i => i.Id == c.PrescriptionItemId)?.Dosage ?? ""),
            new XElement("SO_DANG_KY", c.Drug?.RegistrationNo ?? ""), new XElement("SO_LUONG", N(c.Quantity)), new XElement("DON_GIA", N(c.UnitPrice)),
            new XElement("TYLE_TT_BH", N(c.BhytRatePct)), new XElement("THANH_TIEN_BV", N(c.Amount)), new XElement("THANH_TIEN_BH", N(c.BhytAmount)),
            new XElement("T_BHTT", N(c.InsurancePays)), new XElement("T_BNCCT", N(c.PatientCoPay)), new XElement("T_BNTT", N(c.PatientSelfPay)),
            new XElement("MUC_HUONG", N(e.AppliedBenefitPct)), new XElement("MA_KHOA", c.Department?.Code ?? ""),
            new XElement("MA_BAC_SI", c.Doctor?.PractitionerCode ?? ""), new XElement("NGAY_YL", D12(c.OrderedAt))))));

        stt = 0;
        var xml3 = new XElement("CHITIEU_CHITIET_DVKT_VTYT", new XElement("DSACH_CHI_TIET_DVKT", services.Select(c =>
        {
            var item = e.ServiceOrders.SelectMany(o => o.Items).FirstOrDefault(i => i.Id == c.ServiceOrderItemId);
            return new XElement("CHI_TIET_DVKT",
                new XElement("MA_LK", e.Number), new XElement("STT", ++stt), new XElement("MA_DICH_VU", c.ServiceItem?.Code ?? ""), new XElement("MA_VAT_TU", c.Source == ChargeSource.Supply ? c.Drug?.Code ?? "" : ""),
                new XElement("MA_NHOM", c.XmlGroup), new XElement("TEN_DICH_VU", c.ServiceItem?.Name ?? c.Name), new XElement("DON_VI_TINH", c.Unit),
                new XElement("SO_LUONG", N(c.Quantity)), new XElement("DON_GIA_BV", N(c.UnitPrice)), new XElement("DON_GIA_BH", N(c.BhytUnitPrice)),
                new XElement("TYLE_TT_BH", N(c.BhytRatePct)), new XElement("THANH_TIEN_BV", N(c.Amount)), new XElement("THANH_TIEN_BH", N(c.BhytAmount)),
                new XElement("T_BHTT", N(c.InsurancePays)), new XElement("T_BNCCT", N(c.PatientCoPay)), new XElement("T_BNTT", N(c.PatientSelfPay)),
                new XElement("MUC_HUONG", N(e.AppliedBenefitPct)), new XElement("MA_KHOA", c.Department?.Code ?? ""), new XElement("MA_GIUONG", c.BedId is int bed ? bedCodes.GetValueOrDefault(bed, "") : ""),
                new XElement("MA_BAC_SI", c.Doctor?.PractitionerCode ?? ""), new XElement("NGAY_YL", D12(c.OrderedAt)), new XElement("NGAY_KQ", D12(item?.ResultAt)));
        })));

        stt = 0;
        var items = e.ServiceOrders.SelectMany(o => o.Items).Where(i => i.Status == OrderItemStatus.Completed).ToList();
        var xml4Rows = new List<XElement>();
        foreach (var i in items)
        {
            if (i.Results.Any())
                foreach (var r in i.Results.OrderBy(r => r.LabParameter!.SortOrder))
                    xml4Rows.Add(new XElement("CHI_TIET_CLS", new XElement("MA_LK", e.Number), new XElement("STT", ++stt), new XElement("MA_DICH_VU", i.ServiceItem!.Code),
                        new XElement("MA_CHI_SO", r.LabParameter!.Code), new XElement("TEN_CHI_SO", r.LabParameter.Name), new XElement("GIA_TRI", r.Value),
                        new XElement("DON_VI_DO", r.LabParameter.Unit ?? ""), new XElement("MO_TA", ""), new XElement("KET_LUAN", i.Conclusion ?? ""),
                        new XElement("NGAY_KQ", D12(i.ResultAt)), new XElement("MA_BS_DOC_KQ", i.ApprovedBy?.PractitionerCode ?? "")));
            else
                xml4Rows.Add(new XElement("CHI_TIET_CLS", new XElement("MA_LK", e.Number), new XElement("STT", ++stt), new XElement("MA_DICH_VU", i.ServiceItem!.Code),
                    new XElement("MA_CHI_SO", ""), new XElement("TEN_CHI_SO", ""), new XElement("GIA_TRI", ""), new XElement("DON_VI_DO", ""),
                    new XElement("MO_TA", i.ResultText ?? ""), new XElement("KET_LUAN", i.Conclusion ?? ""),
                    new XElement("NGAY_KQ", D12(i.ResultAt)), new XElement("MA_BS_DOC_KQ", i.ApprovedBy?.PractitionerCode ?? "")));
        }
        var xml4 = new XElement("CHITIEU_CHITIET_DICHVUCANLAMSANG", new XElement("DSACH_CHI_TIET_CLS", xml4Rows));

        stt = 0;
        var notes = e.TreatmentNotes.OrderBy(n => n.NoteAt).ToList();
        var xml5Rows = notes.Select(n => new XElement("CHI_TIET_DIEN_BIEN_BENH",
            new XElement("MA_LK", e.Number), new XElement("STT", ++stt), new XElement("DIEN_BIEN_LS", n.Progress), new XElement("GIAI_DOAN_BENH", ""),
            new XElement("HOI_CHAN", ""), new XElement("PHAU_THUAT", ""), new XElement("THOI_DIEM_DBLS", D12(n.NoteAt)),
            new XElement("NGUOI_THUC_HIEN", n.Doctor?.PractitionerCode ?? ""))).ToList();
        if (!xml5Rows.Any() && !string.IsNullOrWhiteSpace(e.Examination))
            xml5Rows.Add(new XElement("CHI_TIET_DIEN_BIEN_BENH", new XElement("MA_LK", e.Number), new XElement("STT", 1),
                new XElement("DIEN_BIEN_LS", e.Examination), new XElement("GIAI_DOAN_BENH", ""), new XElement("HOI_CHAN", ""), new XElement("PHAU_THUAT", ""),
                new XElement("THOI_DIEM_DBLS", D12(e.ExamStartedAt ?? e.ReceivedAt)), new XElement("NGUOI_THUC_HIEN", e.Doctor?.PractitionerCode ?? "")));
        var xml5 = new XElement("CHITIEU_CHITIET_DIENBIENLAMSANG", new XElement("DSACH_CHI_TIET_DIEN_BIEN_BENH", xml5Rows));

        var files = new List<XElement> { File("XML1", xml1) };
        if (drugs.Any()) files.Add(File("XML2", xml2));
        if (services.Any()) files.Add(File("XML3", xml3));
        if (xml4Rows.Any()) files.Add(File("XML4", xml4));
        if (xml5Rows.Any()) files.Add(File("XML5", xml5));
        return new XElement("HOSO", files);
    }

    /// <summary>Giải mã lô để xem trước: (MA_LK, loại file, nội dung XML)</summary>
    public static List<(string MaLk, string Type, string Xml)> Decode(string batchXml)
    {
        var list = new List<(string, string, string)>();
        var doc = XDocument.Parse(batchXml);
        foreach (var hs in doc.Descendants("HOSO"))
        {
            string maLk = "";
            foreach (var f in hs.Elements("FILEHOSO"))
            {
                var type = f.Element("LOAIHOSO")?.Value ?? "";
                var content = Encoding.UTF8.GetString(Convert.FromBase64String(f.Element("NOIDUNGFILE")?.Value ?? ""));
                if (type == "XML1") maLk = XDocument.Parse(content).Descendants("MA_LK").FirstOrDefault()?.Value ?? "";
                list.Add((maLk, type, XDocument.Parse(content).ToString()));
            }
        }
        return list;
    }
}

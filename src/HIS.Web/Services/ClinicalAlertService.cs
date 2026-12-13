using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

public class ClinicalAlertService
{
    private readonly HisDbContext _db;
    public ClinicalAlertService(HisDbContext db) => _db = db;

    /// <summary>eGFR tính từ kết quả creatinin đã duyệt gần nhất của người bệnh (trong 12 tháng)</summary>
    public async Task<(int Egfr, DateTime At)?> LatestEgfrAsync(Patient p)
    {
        var since = DateTime.Now.AddMonths(-12);
        var row = await _db.LabResults
            .Where(r => r.LabParameter!.Code == "CRE" && r.ServiceOrderItem!.ApprovedById != null && r.ServiceOrderItem.Status != OrderItemStatus.Cancelled
                        && r.ServiceOrderItem.ServiceOrder!.Encounter!.PatientId == p.Id && r.ServiceOrderItem.ResultAt >= since)
            .OrderByDescending(r => r.ServiceOrderItem!.ResultAt).Select(r => new { r.Value, r.ServiceOrderItem!.ResultAt }).FirstOrDefaultAsync();
        if (row == null || !decimal.TryParse(row.Value.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var cre))
            return null;
        var egfr = ClinicalDecision.Egfr(cre, p.Age, p.Gender);
        return egfr == null ? null : (egfr.Value, row.ResultAt!.Value);
    }

    /// <summary>Suy ra từ chẩn đoán sản khoa (ICD O…, Z33–Z35) hoặc phiếu khám thai của hồ sơ này</summary>
    public async Task<bool> IsPregnantAsync(Encounter enc, Patient patient)
    {
        if (patient.Gender != Gender.Female) return false;
        var codes = (enc.SecondaryIcds ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (enc.MainIcdId != null && await _db.Icds.Where(i => i.Id == enc.MainIcdId).Select(i => i.Code).FirstOrDefaultAsync() is { } main) codes.Add(main);
        return codes.Any(c => c.StartsWith('O') || c.StartsWith("Z33") || c.StartsWith("Z34") || c.StartsWith("Z35"))
            || await _db.ClinicalForms.AnyAsync(f => f.EncounterId == enc.Id && f.Type == "KHAMTHAI" && !f.IsCancelled);
    }

    public async Task<List<ClinicalAlert>> ForEncounterAsync(Encounter enc, IReadOnlyList<VitalSign> vitalsNewestFirst)
    {
        var alerts = new List<ClinicalAlert>();
        var patient = enc.Patient!;
        var vital = vitalsNewestFirst.FirstOrDefault();
        // NEWS2 không áp dụng cho trẻ dưới 16 tuổi và phụ nữ mang thai
        if (vital != null && patient.Age >= 16 && ClinicalDecision.News2(vital) is { } news && (news.Score >= 5 || news.SingleRed))
            alerts.Add(new ClinicalAlert(news.Score >= 7 ? "danger" : "warning", L("NEWS2 = {0} – nguy cơ {1}", news.Score, L(news.Risk).ToLower()),
                L("Theo sinh hiệu lúc {0}. Đánh giá lại người bệnh; không áp dụng khi đang mang thai.", vital.MeasuredAt.ToDateTime())));

        var labs = await _db.LabResults
            .Where(r => r.ServiceOrderItem!.ServiceOrder!.EncounterId == enc.Id && r.ServiceOrderItem.ApprovedById != null && r.ServiceOrderItem.Status != OrderItemStatus.Cancelled)
            .Select(r => new { r.LabParameter!.Code, r.LabParameter.Name, r.LabParameter.Unit, r.Value }).ToListAsync();
        foreach (var r in labs.Where(r => ClinicalDecision.IsCritical(r.Code, r.Value)))
            alerts.Add(new ClinicalAlert("danger", L("Kết quả xét nghiệm nguy kịch"), L("{0}: {1} {2}. Báo bác sĩ điều trị và đánh giá ngay.", r.Name, r.Value, r.Unit ?? "")));

        var drugs = (await _db.PrescriptionItems
            .Where(i => i.Prescription!.EncounterId == enc.Id && i.Prescription.Status != PrescriptionStatus.Cancelled)
            .Select(i => i.Drug!).ToListAsync()).DistinctBy(d => d.Id).ToList();
        alerts.AddRange(ClinicalDecision.Population(drugs, patient.Age, await IsPregnantAsync(enc, patient)));

        if (await LatestEgfrAsync(patient) is { } kidney)
        {
            alerts.AddRange(ClinicalDecision.Renal(drugs, kidney.Egfr));
            if (kidney.Egfr < 60)
                alerts.Add(new ClinicalAlert("warning", L("eGFR {0} mL/phút/1,73m²", kidney.Egfr), L("Tính từ creatinin ngày {0}. Lưu ý liều thuốc và thuốc cản quang.", kidney.At.ToDate())));
        }
        return alerts;
    }
}

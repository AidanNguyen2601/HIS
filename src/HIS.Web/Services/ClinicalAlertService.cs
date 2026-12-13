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

    public async Task<List<ClinicalAlert>> ForEncounterAsync(Encounter enc, IReadOnlyList<VitalSign> vitalsNewestFirst)
    {
        var alerts = new List<ClinicalAlert>();
        var patient = enc.Patient!;
        var vital = vitalsNewestFirst.FirstOrDefault();
        // NEWS2 không áp dụng cho trẻ dưới 16 tuổi và phụ nữ mang thai
        if (vital != null && patient.Age >= 16 && ClinicalDecision.News2(vital) is { } news && (news.Score >= 5 || news.SingleRed))
            alerts.Add(new ClinicalAlert(news.Score >= 7 ? "danger" : "warning", $"NEWS2 = {news.Score} – nguy cơ {news.Risk.ToLower()}",
                $"Theo sinh hiệu lúc {vital.MeasuredAt.ToDateTime()}. Đánh giá lại người bệnh; không áp dụng khi đang mang thai."));

        if (await LatestEgfrAsync(patient) is { } kidney)
        {
            var drugs = await _db.PrescriptionItems
                .Where(i => i.Prescription!.EncounterId == enc.Id && i.Prescription.Status != PrescriptionStatus.Cancelled)
                .Select(i => i.Drug!).ToListAsync();
            alerts.AddRange(ClinicalDecision.Renal(drugs.DistinctBy(d => d.Id), kidney.Egfr));
            if (kidney.Egfr < 60)
                alerts.Add(new ClinicalAlert("warning", $"eGFR {kidney.Egfr} mL/phút/1,73m²", $"Tính từ creatinin ngày {kidney.At.ToDate()}. Lưu ý liều thuốc và thuốc cản quang."));
        }
        return alerts;
    }
}

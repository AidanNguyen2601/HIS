using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using static HIS.Web.Infrastructure.Lang;

namespace HIS.Web.Services;

/// <summary>Điều dưỡng thực hiện y lệnh thuốc: đúng người bệnh, không vượt số đã cấp</summary>
public class MarService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public MarService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    public async Task<MedicationAdministration> RecordAsync(int encounterId, int itemId, decimal quantity, AdministrationStatus status, string? patientCode, string? note)
    {
        var enc = await _db.Encounters.Include(e => e.Patient).FirstOrDefaultAsync(e => e.Id == encounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (enc.Status != EncounterStatus.Admitted) throw new BusinessException(L("Người bệnh không còn điều trị nội trú."));
        // Quét vòng tay (hoặc gõ mã) để chắc chắn đúng người bệnh
        if (!string.Equals(patientCode?.Trim(), enc.Patient!.Code, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException(L("Mã bệnh nhân quét được không khớp người bệnh của y lệnh này."));
        await _db.LockAsync($"mar:{itemId}");
        var item = await _db.PrescriptionItems.Include(i => i.Drug).Include(i => i.Prescription)
            .FirstOrDefaultAsync(i => i.Id == itemId && i.Prescription!.EncounterId == encounterId && i.Prescription.Type == PrescriptionType.Inpatient)
            ?? throw new BusinessException(L("Không tìm thấy y lệnh."));
        if (item.Prescription!.Status != PrescriptionStatus.Dispensed) throw new BusinessException(L("Khoa Dược chưa cấp phát y lệnh này."));
        if (!Enum.IsDefined(status)) throw new BusinessException(L("Trạng thái không hợp lệ."));
        if (status == AdministrationStatus.Given)
        {
            if (quantity <= 0) throw new BusinessException(L("Số lượng dùng phải lớn hơn 0."));
            var given = await _db.Administrations.Where(a => a.PrescriptionItemId == itemId && a.Status == AdministrationStatus.Given).SumAsync(a => a.Quantity);
            if (given + quantity > item.Quantity) throw new BusinessException(L("Vượt số lượng đã cấp: còn lại {0}.", (item.Quantity - given).ToQty()));
        }
        else
        {
            if (string.IsNullOrWhiteSpace(note)) throw new BusinessException(L("Nhập lý do không dùng thuốc."));
            quantity = 0;
        }
        var row = new MedicationAdministration
        {
            EncounterId = encounterId, PrescriptionItemId = itemId, At = DateTime.Now, Quantity = quantity, Status = status, Note = note?.Trim(), NurseId = _me.Id
        };
        _db.Administrations.Add(row);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Thực hiện y lệnh", "MedicationAdministration", row.Id, enc.PatientId, $"{enc.Number} – {item.Drug!.Name} × {quantity.ToQty()} ({status.GetVietnameseName()})");
        return row;
    }
}

public class CashShiftService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly AuditService _audit;
    public CashShiftService(HisDbContext db, CurrentUser me, AuditService audit) { _db = db; _me = me; _audit = audit; }

    public Task<CashShift?> OpenShiftAsync(int cashierId) => _db.CashShifts.FirstOrDefaultAsync(s => s.CashierId == cashierId && s.ClosedAt == null);

    public async Task<(decimal Cash, decimal Card, decimal Transfer)> TotalsAsync(CashShift shift)
    {
        var until = shift.ClosedAt ?? DateTime.Now;
        var payments = await _db.Payments.Where(p => p.CashierId == shift.CashierId && p.PaidAt >= shift.OpenedAt && p.PaidAt <= until && !p.IsCancelled).ToListAsync();
        decimal Sum(PaymentMethod m) => payments.Where(p => p.Method == m).Sum(p => p.SignedAmount);
        return (Sum(PaymentMethod.Cash), Sum(PaymentMethod.Card), Sum(PaymentMethod.Transfer));
    }

    public async Task<CashShift> OpenAsync(decimal openingFloat)
    {
        var id = _me.Id ?? throw new BusinessException(L("Chưa đăng nhập."));
        if (openingFloat < 0) throw new BusinessException(L("Tiền đầu ca không được âm."));
        await _db.LockAsync($"shift:{id}");
        if (await OpenShiftAsync(id) != null) throw new BusinessException(L("Bạn đang có một ca chưa chốt."));
        var now = DateTime.Now;
        var shift = new CashShift { Number = await DocNumbers.NextAsync(_db, _db.CashShifts.Select(s => s.Number), "CA", now), CashierId = id, OpenedAt = now, OpeningFloat = openingFloat };
        _db.CashShifts.Add(shift);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Mở ca thu ngân", "CashShift", shift.Id, null, shift.Number);
        return shift;
    }

    public async Task<CashShift> CloseAsync(decimal countedCash, string? note)
    {
        var id = _me.Id ?? throw new BusinessException(L("Chưa đăng nhập."));
        await _db.LockAsync($"shift:{id}");
        var shift = await OpenShiftAsync(id) ?? throw new BusinessException(L("Bạn chưa mở ca."));
        if (countedCash < 0) throw new BusinessException(L("Số tiền đếm được không được âm."));
        var (cash, card, transfer) = await TotalsAsync(shift);
        shift.ExpectedCash = shift.OpeningFloat + cash;
        if (countedCash != shift.ExpectedCash && string.IsNullOrWhiteSpace(note))
            throw new BusinessException(L("Tiền đếm được lệch {0} đ so với sổ: ghi rõ lý do.", (countedCash - shift.ExpectedCash).ToMoney()));
        shift.CountedCash = countedCash; shift.CardTotal = card; shift.TransferTotal = transfer; shift.ClosedAt = DateTime.Now; shift.Note = note?.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Chốt ca thu ngân", "CashShift", shift.Id, null, $"{shift.Number} – lệch {(countedCash - shift.ExpectedCash).ToMoney()} đ");
        return shift;
    }

    /// <summary>Kế toán đối chiếu sao kê: đánh dấu khoản chuyển khoản / thẻ đã về tài khoản</summary>
    public async Task<int> ConfirmAsync(int[] paymentIds)
    {
        var list = await _db.Payments.Where(p => paymentIds.Contains(p.Id) && !p.IsCancelled && p.ConfirmedAt == null && p.Method != PaymentMethod.Cash).ToListAsync();
        if (list.Count == 0) throw new BusinessException(L("Chưa chọn khoản nào để đối chiếu."));
        foreach (var p in list) { p.ConfirmedAt = DateTime.Now; p.ConfirmedById = _me.Id; }
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Đối chiếu tiền về tài khoản", "Payment", null, null, string.Join(", ", list.Select(p => p.Number)));
        return list.Count;
    }
}

/// <summary>Khoa dự trù thuốc / vật tư, khoa Dược cấp, khoa hoàn trả phần thừa</summary>
public class RequisitionService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    private readonly PharmacyService _pharmacy;
    private readonly AuditService _audit;
    public RequisitionService(HisDbContext db, CurrentUser me, PharmacyService pharmacy, AuditService audit) { _db = db; _me = me; _pharmacy = pharmacy; _audit = audit; }

    public async Task<DrugRequisition> CreateAsync(int departmentId, IReadOnlyCollection<(int DrugId, decimal Qty)> lines, string? note)
    {
        var department = await _db.Departments.FindAsync(departmentId) ?? throw new BusinessException(L("Chọn khoa dự trù."));
        var items = lines.Where(l => l.DrugId > 0 && l.Qty > 0).GroupBy(l => l.DrugId).Select(g => new DrugRequisitionLine { DrugId = g.Key, Quantity = g.Sum(x => x.Qty) }).ToList();
        if (items.Count == 0) throw new BusinessException(L("Nhập ít nhất một dòng thuốc."));
        var now = DateTime.Now;
        var r = new DrugRequisition
        {
            Number = await DocNumbers.NextAsync(_db, _db.Requisitions.Select(x => x.Number), "DT", now),
            DepartmentId = department.Id, CreatedAt = now, CreatedById = _me.Id, Note = note?.Trim(), Lines = items
        };
        _db.Requisitions.Add(r);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Dự trù thuốc", "DrugRequisition", r.Id, null, $"{r.Number} – {department.Name}");
        return r;
    }

    private async Task<DrugRequisition> PendingAsync(int id)
    {
        var r = await _db.Requisitions.Include(x => x.Lines).ThenInclude(l => l.Drug).Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == id)
            ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        if (r.Status != RequisitionStatus.Pending) throw new BusinessException(L("Phiếu dự trù đã được xử lý."));
        return r;
    }

    public async Task IssueAsync(int id, int warehouseId)
    {
        var r = await PendingAsync(id);
        var tx = await _pharmacy.IssueAsync(warehouseId, StockTxType.DepartmentIssue, r.Lines.Select(l => (l.Drug!, l.Quantity)).ToList(), null, $"Cấp {r.Number} cho {r.Department!.Name}");
        r.Status = RequisitionStatus.Issued; r.HandledAt = DateTime.Now; r.HandledById = _me.Id; r.StockTransactionId = tx.Id;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Cấp thuốc cho khoa", "DrugRequisition", r.Id, null, $"{r.Number} – {tx.Number}");
    }

    public async Task RejectAsync(int id, string? reason)
    {
        var r = await PendingAsync(id);
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do từ chối."));
        r.Status = RequisitionStatus.Rejected; r.HandledAt = DateTime.Now; r.HandledById = _me.Id; r.Note = $"{r.Note} (Từ chối: {reason.Trim()})".Trim();
        if (r.Note.Length > 300) r.Note = r.Note[..300];
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Từ chối dự trù", "DrugRequisition", r.Id, null, r.Number);
    }

    /// <summary>Số đã hoàn trả của từng lô trong một phiếu xuất</summary>
    public async Task<Dictionary<int, decimal>> ReturnedAsync(int sourceTransactionId) =>
        (await _db.StockLines.Where(l => l.StockTransaction!.SourceTransactionId == sourceTransactionId && l.StockTransaction.Type == StockTxType.DepartmentReturn)
            .Select(l => new { l.DrugLotId, l.Quantity }).ToListAsync())
        .GroupBy(x => x.DrugLotId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

    public async Task ReturnAsync(int requisitionId, IReadOnlyDictionary<int, decimal> byLineId)
    {
        var r = await _db.Requisitions.Include(x => x.Department).FirstOrDefaultAsync(x => x.Id == requisitionId) ?? throw new BusinessException(L("Không tìm thấy phiếu."));
        if (r.Status != RequisitionStatus.Issued || r.StockTransactionId == null) throw new BusinessException(L("Chỉ hoàn trả phiếu đã cấp."));
        await _db.LockAsync($"return:{r.Id}");
        var source = await _db.StockTransactions.Include(t => t.Lines).ThenInclude(l => l.DrugLot).FirstAsync(t => t.Id == r.StockTransactionId);
        var returned = await ReturnedAsync(source.Id);
        var wanted = source.Lines.Select(l => (Line: l, Qty: byLineId.GetValueOrDefault(l.Id))).Where(x => x.Qty != 0).ToList();
        if (wanted.Count == 0) throw new BusinessException(L("Nhập số lượng hoàn trả."));
        foreach (var (line, qty) in wanted)
            if (qty < 0 || qty > -line.Quantity - returned.GetValueOrDefault(line.DrugLotId!.Value))
                throw new BusinessException(L("Lô {0}: số hoàn trả vượt số đã cấp còn lại.", line.LotNo));
        var now = DateTime.Now;
        var tx = new StockTransaction
        {
            Number = await DocNumbers.NextAsync(_db, _db.StockTransactions.Select(t => t.Number), "HK", now), Date = now, Type = StockTxType.DepartmentReturn,
            WarehouseId = source.WarehouseId, SourceTransactionId = source.Id, Note = $"{r.Department!.Name} hoàn trả phiếu {r.Number}", CreatedById = _me.Id
        };
        foreach (var (line, qty) in wanted)
        {
            line.DrugLot!.Quantity += qty;
            tx.Lines.Add(new StockTransactionLine { DrugId = line.DrugId, DrugLot = line.DrugLot, LotNo = line.LotNo, ExpiryDate = line.ExpiryDate, Quantity = qty, UnitCost = line.UnitCost });
        }
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Khoa hoàn trả thuốc", "DrugRequisition", r.Id, null, $"{r.Number} – {tx.Number}");
    }
}

/// <summary>Gộp hồ sơ người bệnh trùng: chuyển toàn bộ dữ liệu sang hồ sơ giữ lại, không xóa hồ sơ cũ</summary>
public class PatientMergeService
{
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    public PatientMergeService(HisDbContext db, AuditService audit) { _db = db; _audit = audit; }

    public async Task MergeAsync(int sourceId, int targetId, string? reason)
    {
        if (sourceId == targetId) throw new BusinessException(L("Chọn hai hồ sơ khác nhau."));
        if (string.IsNullOrWhiteSpace(reason)) throw new BusinessException(L("Nhập lý do gộp hồ sơ."));
        await _db.LockAsync("patient:merge");
        var source = await _db.Patients.FindAsync(sourceId) ?? throw new BusinessException(L("Không tìm thấy bệnh nhân."));
        var target = await _db.Patients.FindAsync(targetId) ?? throw new BusinessException(L("Không tìm thấy bệnh nhân."));
        if (source.MergedIntoId != null || target.MergedIntoId != null) throw new BusinessException(L("Hồ sơ này đã được gộp trước đó."));
        var active = new[] { EncounterStatus.Waiting, EncounterStatus.InExam, EncounterStatus.Admitted };
        if (await _db.Encounters.AnyAsync(e => e.PatientId == sourceId && active.Contains(e.Status))
            && await _db.Encounters.AnyAsync(e => e.PatientId == targetId && active.Contains(e.Status)))
            throw new BusinessException(L("Cả hai hồ sơ đều đang có lượt khám chưa kết thúc. Kết thúc hoặc hủy một lượt trước khi gộp."));

        // Tài khoản cổng là duy nhất cho mỗi người: giữ của hồ sơ đích nếu cả hai đều có
        if (await _db.PortalAccounts.AnyAsync(a => a.PatientId == targetId))
            await _db.PortalAccounts.Where(a => a.PatientId == sourceId).ExecuteDeleteAsync();

        // Mọi bảng có khóa ngoại tới bệnh nhân, lấy từ mô hình để bảng thêm sau này không bị sót
        var patientType = _db.Model.FindEntityType(typeof(Patient))!;
        foreach (var fk in patientType.GetReferencingForeignKeys().Where(f => f.DeclaringEntityType != patientType))
        {
            var table = fk.DeclaringEntityType.GetTableName()!;
            var column = fk.Properties[0].GetColumnName();
#pragma warning disable EF1002 // tên bảng, cột lấy từ mô hình, không phải dữ liệu người dùng
            await _db.Database.ExecuteSqlRawAsync($"UPDATE \"{table}\" SET \"{column}\" = {{0}} WHERE \"{column}\" = {{1}}", targetId, sourceId);
#pragma warning restore EF1002
        }
        await _db.AuditLogs.Where(a => a.PatientId == sourceId).ExecuteUpdateAsync(s => s.SetProperty(a => a.PatientId, targetId));
        await _db.RecordChanges.Where(a => a.PatientId == sourceId).ExecuteUpdateAsync(s => s.SetProperty(a => a.PatientId, targetId));

        // Dị ứng là thông tin an toàn: gộp cả hai, không để mất
        var allergies = string.Join("; ", new[] { target.Allergies, source.Allergies }.Where(a => !string.IsNullOrWhiteSpace(a)).Distinct(StringComparer.OrdinalIgnoreCase));
        if (allergies.Length > 500) throw new BusinessException(L("Tiền sử dị ứng gộp lại dài quá 500 ký tự. Rút gọn ở một hồ sơ trước."));
        target.Allergies = allergies.Length == 0 ? null : allergies;
        target.IdentityNo ??= source.IdentityNo;
        target.Phone ??= source.Phone;
        target.Address ??= source.Address;
        target.InsuranceCardNo ??= source.InsuranceCardNo;
        if (target.BloodGroup != null && source.BloodGroup != null && target.BloodGroup != source.BloodGroup)
            throw new BusinessException(L("Hai hồ sơ ghi hai nhóm máu khác nhau. Định nhóm lại trước khi gộp."));
        target.BloodGroup ??= source.BloodGroup;
        source.IdentityNo = null; source.InsuranceCardNo = null; source.Phone = null;
        source.MergedIntoId = targetId;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("Gộp hồ sơ người bệnh", "Patient", sourceId, targetId, $"{source.Code} → {target.Code}: {reason.Trim()}");
    }
}

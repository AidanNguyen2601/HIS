using HIS.Web.Models.Entities;

namespace HIS.Web.Infrastructure;

/// <summary>
/// Cột sắp xếp / lọc được của các danh sách phân trang tại máy chủ. Số cột là vị trí trong bảng trên màn hình,
/// nên khi thêm hay đổi chỗ cột trong view phải sửa ở đây.
/// </summary>
public static class Grids
{
    public static ServerGrid<Patient> Patients => new ServerGrid<Patient>("patients").Key(p => p.Id)
        .Text(0, p => p.Code).Text(1, p => p.FullName).Date(2, p => p.DateOfBirth).Enum(3, p => p.Gender)
        .Text(6, p => p.InsuranceCardNo).Text(7, p => p.Address);

    public static ServerGrid<Icd10> Icd => new ServerGrid<Icd10>("icd").Key(i => i.Id)
        .Text(0, i => i.Code).Text(1, i => i.Name).Text(2, i => i.Chapter);

    public static ServerGrid<StockTransaction> StockTransactions => new ServerGrid<StockTransaction>("stock-tx").Key(x => x.Id)
        .Text(0, x => x.Number).Date(1, x => x.Date).Enum(2, x => x.Type).Text(3, x => x.Warehouse!.Name)
        .Text(4, x => x.CounterWarehouse!.Name, x => x.Supplier!.Name)
        .Number(5, x => x.Lines.Sum(l => Math.Abs(l.Quantity * l.UnitCost)))
        .Text(6, x => x.CreatedBy!.FullName).Text(7, x => x.Note);

    public static ServerGrid<AuditLog> Audit => new ServerGrid<AuditLog>("audit").Key(a => a.Id)
        .Date(0, a => a.At).Text(1, a => a.Username).Text(2, a => a.Action).Text(3, a => a.Entity)
        .Text(5, a => a.Detail).Text(6, a => a.Ip);

    /// <param name="settled">Tab đã thanh toán có thêm cột ngày quyết toán và hai cột tiền</param>
    public static ServerGrid<Encounter> Billing(bool settled)
    {
        var grid = new ServerGrid<Encounter>("billing").Key(e => e.Id)
            .Text(0, e => e.Number).Text(1, e => e.Patient!.FullName, e => e.Patient!.Code).Enum(2, e => e.Type)
            .Enum(3, e => e.Category).Text(4, e => e.Department!.Name).Enum(6, e => e.Status);
        return settled
            ? grid.Date(5, e => e.SettledAt).Number(7, e => e.TotalCost).Number(8, e => e.PatientCoPay + e.PatientSelfPay)
            : grid.Date(5, e => e.EndedAt ?? e.AdmittedAt ?? e.ReceivedAt);
    }

    public static ServerGrid<Payment> Cashbook => new ServerGrid<Payment>("cashbook").Key(p => p.Id)
        .Text(0, p => p.Number).Date(1, p => p.PaidAt).Text(2, p => p.Encounter!.Patient!.FullName).Text(3, p => p.Encounter!.Number)
        .Enum(4, p => p.Kind).Enum(5, p => p.Method)
        .Number(6, p => p.Kind != PaymentKind.Refund ? p.Amount : 0).Number(7, p => p.Kind == PaymentKind.Refund ? p.Amount : 0)
        .Text(8, p => p.Cashier!.FullName);

    public static ServerGrid<ServiceOrderItem> Paraclinical => new ServerGrid<ServiceOrderItem>("paraclinical").Key(i => i.Id)
        .Date(0, i => i.ServiceOrder!.OrderedAt).Text(1, i => i.ServiceOrder!.Number)
        .Text(2, i => i.ServiceOrder!.Encounter!.Patient!.FullName, i => i.ServiceOrder!.Encounter!.Number)
        .Text(3, i => i.ServiceItem!.Name).Text(4, i => i.ServiceOrder!.Department!.Name).Enum(6, i => i.Status);

    public static ServerGrid<CashShift> Shifts => new ServerGrid<CashShift>("shifts").Key(s => s.Id)
        .Text(0, s => s.Number).Text(1, s => s.Cashier!.FullName).Date(2, s => s.ClosedAt)
        .Number(3, s => s.ExpectedCash).Number(4, s => s.CountedCash).Number(5, s => s.CountedCash - s.ExpectedCash)
        .Number(6, s => s.CardTotal).Number(7, s => s.TransferTotal).Text(8, s => s.Note);

    public static ServerGrid<MedicalArchive> Archive => new ServerGrid<MedicalArchive>("archive").Key(a => a.Id)
        .Text(0, a => a.ArchiveNo).Text(1, a => a.Encounter!.Number).Text(2, a => a.Encounter!.Patient!.FullName).Text(3, a => a.Location)
        .Text(4, a => a.Loans.Where(l => l.ReturnedAt == null).Select(l => l.Borrower).FirstOrDefault());

    public static ServerGrid<BhytRejection> Rejections => new ServerGrid<BhytRejection>("rejections").Key(r => r.Id)
        .Text(0, r => r.Encounter!.Number).Text(1, r => r.Encounter!.Patient!.FullName).Number(2, r => r.Amount)
        .Text(3, r => r.Reason).Date(4, r => r.RecordedAt).Enum(5, r => r.Status);

    public static ServerGrid<Encounter> InsuranceRecords => new ServerGrid<Encounter>("insurance-pending").Key(e => e.Id)
        .Text(0, e => e.Number).Text(1, e => e.Patient!.FullName).Text(2, e => e.CardNo).SortOnly(3, e => e.Type)
        .Text(4, e => e.MainIcd!.Code).Number(5, e => e.TotalCost).Number(6, e => e.InsurancePays)
        .Number(7, e => e.AppliedBenefitPct).Text(8, e => e.BhytBatch!.Number);

    public static ServerGrid<SystemEvent> Alerts => new ServerGrid<SystemEvent>("alerts").Key(e => e.Id)
        .Date(0, e => e.At).Text(1, e => e.Message).Date(2, e => e.NotifiedAt).Text(3, e => e.Error);

    public static ServerGrid<BloodUnit> Blood => new ServerGrid<BloodUnit>("blood").Key(u => u.Id)
        .Text(0, u => u.Code).Enum(1, u => u.Component).SortOnly(2, u => u.Group).Number(3, u => u.VolumeMl)
        .Date(4, u => u.ExpiryDate).Enum(5, u => u.Status);

    public static ServerGrid<AntibioticRequest> AntibioticDone => new ServerGrid<AntibioticRequest>("antibiotic-done").Key(r => r.Id)
        .Text(0, r => r.Prescription!.Number).Text(1, r => r.Prescription!.Encounter!.Patient!.FullName).Text(2, r => r.Drug!.Name)
        .Enum(3, r => r.Status).Text(4, r => r.ReviewedBy!.FullName);
}

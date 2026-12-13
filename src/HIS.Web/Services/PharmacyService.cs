using static HIS.Web.Infrastructure.Lang;
using Microsoft.EntityFrameworkCore;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;

namespace HIS.Web.Services;

public record ReceiptLineInput(int DrugId, string LotNo, DateTime ExpiryDate, decimal Quantity, decimal UnitCost);
public record QtyLineInput(int DrugId, decimal Quantity);

/// <summary>
/// Kho dược: tồn theo lô – hạn dùng, xuất theo nguyên tắc FEFO (hết hạn trước xuất trước),
/// không xuất lô đã hết hạn.
/// </summary>
public class PharmacyService
{
    private readonly HisDbContext _db;
    private readonly CurrentUser _me;
    public PharmacyService(HisDbContext db, CurrentUser me) { _db = db; _me = me; }

    /// <summary>Tồn thực tế các lô còn hạn</summary>
    public async Task<decimal> OnHandAsync(int warehouseId, int drugId)
    {
        var today = DateTime.Today;
        return await _db.DrugLots.Where(l => l.WarehouseId == warehouseId && l.DrugId == drugId && l.ExpiryDate >= today).SumAsync(l => l.Quantity);
    }

    /// <summary>Tồn khả dụng = tồn còn hạn − số lượng đơn đã kê chưa cấp phát</summary>
    public async Task<decimal> AvailableAsync(int warehouseId, int drugId, int? excludePrescriptionId = null)
    {
        var onHand = await OnHandAsync(warehouseId, drugId);
        var reserved = await _db.PrescriptionItems.Where(i => i.DrugId == drugId && i.Prescription!.WarehouseId == warehouseId
            && i.Prescription.Status == PrescriptionStatus.Pending && i.PrescriptionId != excludePrescriptionId).SumAsync(i => i.Quantity);
        return onHand - reserved;
    }

    public async Task<Dictionary<int, decimal>> OnHandByDrugAsync(int warehouseId)
    {
        var today = DateTime.Today;
        return (await _db.DrugLots.Where(l => l.WarehouseId == warehouseId && l.ExpiryDate >= today && l.Quantity > 0)
                .Select(l => new { l.DrugId, l.Quantity }).ToListAsync())
            .GroupBy(x => x.DrugId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
    }

    private async Task<string> NextNumberAsync(StockTxType type, DateTime date)
    {
        var prefix = type switch
        {
            StockTxType.Receipt => "PN", StockTxType.TransferOut => "XC", StockTxType.TransferIn => "NC",
            StockTxType.DispenseOutpatient => "CPN", StockTxType.DispenseInpatient => "CPT", StockTxType.Adjust => "KK", StockTxType.Consume => "XVT", StockTxType.ConsumeReturn => "HVT", StockTxType.DepartmentIssue => "XK", StockTxType.DepartmentReturn => "HK", _ => "XH"
        };
        return await DocNumbers.NextAsync(_db, _db.StockTransactions.Select(t => t.Number), prefix, date);
    }

    private async Task<DrugLot> GetOrCreateLotAsync(int warehouseId, int drugId, string lotNo, DateTime expiry, decimal unitCost)
    {
        var lot = await _db.DrugLots.FirstOrDefaultAsync(l => l.WarehouseId == warehouseId && l.DrugId == drugId && l.LotNo == lotNo && l.ExpiryDate == expiry.Date);
        if (lot == null)
        {
            lot = new DrugLot { WarehouseId = warehouseId, DrugId = drugId, LotNo = lotNo, ExpiryDate = expiry.Date, UnitCost = unitCost };
            _db.DrugLots.Add(lot);
        }
        return lot;
    }

    /// <summary>Lấy hàng theo FEFO; ném lỗi nếu thiếu</summary>
    private async Task<List<(DrugLot Lot, decimal Qty)>> TakeFefoAsync(int warehouseId, int drugId, decimal qty, string drugName)
    {
        var today = DateTime.Today;
        var lots = await _db.DrugLots.Where(l => l.WarehouseId == warehouseId && l.DrugId == drugId && l.Quantity > 0 && l.ExpiryDate >= today)
            .OrderBy(l => l.ExpiryDate).ThenBy(l => l.Id).ToListAsync();
        var have = lots.Sum(l => l.Quantity);
        if (have < qty) throw new BusinessException(L("Không đủ tồn kho còn hạn: {0} (còn {1}, cần {2}).", drugName, have.ToQty(), qty.ToQty()));
        var taken = new List<(DrugLot, decimal)>();
        var left = qty;
        foreach (var l in lots)
        {
            if (left <= 0) break;
            var q = Math.Min(left, l.Quantity);
            l.Quantity -= q; left -= q;
            taken.Add((l, q));
        }
        return taken;
    }

    public async Task<StockTransaction> ReceiveAsync(int warehouseId, int supplierId, string? invoiceNo, IReadOnlyCollection<ReceiptLineInput> lines, string? note)
    {
        var wh = await _db.Warehouses.FindAsync(warehouseId) ?? throw new BusinessException(L("Chọn kho nhập."));
        if (wh.Type != WarehouseType.Main) throw new BusinessException(L("Nhập nhà cung cấp vào kho chính, sau đó chuyển sang kho cấp phát."));
        var items = lines.Where(l => l.Quantity > 0).ToList();
        if (!items.Any()) throw new BusinessException(L("Nhập ít nhất một dòng thuốc."));
        foreach (var l in items)
        {
            if (string.IsNullOrWhiteSpace(l.LotNo)) throw new BusinessException(L("Nhập số lô cho tất cả các dòng."));
            if (l.ExpiryDate.Date <= DateTime.Today) throw new BusinessException(L("Lô {0}: hạn dùng phải sau ngày hôm nay.", l.LotNo));
            if (l.UnitCost < 0) throw new BusinessException(L("Đơn giá nhập không hợp lệ."));
        }
        var now = DateTime.Now;
        var tx = new StockTransaction
        {
            Number = await NextNumberAsync(StockTxType.Receipt, now), Date = now, Type = StockTxType.Receipt, WarehouseId = wh.Id,
            SupplierId = supplierId, InvoiceNo = invoiceNo, Note = note, CreatedById = _me.Id
        };
        var tenders = await MatchTenderAsync(supplierId, items);
        foreach (var l in items)
        {
            var lot = await GetOrCreateLotAsync(wh.Id, l.DrugId, l.LotNo.Trim().ToUpper(), l.ExpiryDate, l.UnitCost);
            lot.Quantity += l.Quantity; lot.UnitCost = l.UnitCost;
            tx.Lines.Add(new StockTransactionLine { DrugId = l.DrugId, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = l.Quantity, UnitCost = l.UnitCost, TenderItemId = tenders.GetValueOrDefault(l) });
        }
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
        return tx;
    }

    /// <summary>
    /// Mặt hàng có trong hợp đồng thầu còn hiệu lực của nhà cung cấp: không được vượt đơn giá và số lượng còn lại.
    /// Mặt hàng ngoài hợp đồng được nhập bình thường.
    /// </summary>
    private async Task<Dictionary<ReceiptLineInput, int?>> MatchTenderAsync(int supplierId, IReadOnlyCollection<ReceiptLineInput> lines)
    {
        var today = DateTime.Today;
        await _db.LockAsync($"tender:{supplierId}");
        var contracts = await _db.TenderItems.Where(i => i.TenderContract!.SupplierId == supplierId && i.TenderContract.IsActive
                && i.TenderContract.ValidFrom <= today && i.TenderContract.ValidTo >= today).OrderBy(i => i.TenderContract!.ValidTo).ToListAsync();
        var ids = contracts.Select(c => (int?)c.Id).ToList();
        var used = (await _db.StockLines.Where(l => ids.Contains(l.TenderItemId)).Select(l => new { l.TenderItemId, l.Quantity }).ToListAsync())
            .GroupBy(x => x.TenderItemId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        var result = new Dictionary<ReceiptLineInput, int?>(ReferenceEqualityComparer.Instance);
        foreach (var l in lines)
        {
            var candidates = contracts.Where(c => c.DrugId == l.DrugId).ToList();
            if (!candidates.Any()) continue;
            var drug = await _db.Drugs.FindAsync(l.DrugId);
            var match = candidates.FirstOrDefault(c => l.UnitCost <= c.UnitPrice && c.Quantity - used.GetValueOrDefault(c.Id) >= l.Quantity);
            if (match == null)
                throw new BusinessException(L("{0}: vượt hợp đồng thầu (đơn giá tối đa {1}, số lượng còn lại {2}).", drug!.Name, candidates.Max(c => c.UnitPrice).ToMoney(), candidates.Max(c => c.Quantity - used.GetValueOrDefault(c.Id)).ToQty()));
            used[match.Id] = used.GetValueOrDefault(match.Id) + l.Quantity;
            result[l] = match.Id;
        }
        return result;
    }

    /// <summary>Xuất kho theo FEFO cho một mục đích ngoài đơn thuốc</summary>
    public async Task<StockTransaction> IssueAsync(int warehouseId, StockTxType type, IReadOnlyCollection<(Drug Drug, decimal Qty)> items, int? encounterId, string note)
    {
        var now = DateTime.Now;
        var tx = new StockTransaction { Number = await NextNumberAsync(type, now), Date = now, Type = type, WarehouseId = warehouseId, EncounterId = encounterId, Note = note, CreatedById = _me.Id };
        foreach (var (drug, qty) in items)
            foreach (var (lot, q) in await TakeFefoAsync(warehouseId, drug.Id, qty, drug.Name))
                tx.Lines.Add(new StockTransactionLine { DrugId = drug.Id, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = -q, UnitCost = lot.UnitCost });
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
        return tx;
    }

    public async Task ReverseIssueAsync(int transactionId)
    {
        var source = await _db.StockTransactions.Include(t => t.Lines).ThenInclude(l => l.DrugLot)
            .FirstOrDefaultAsync(t => t.Id == transactionId && t.Type == StockTxType.Consume) ?? throw new BusinessException(L("Không tìm thấy phiếu xuất vật tư."));
        var now = DateTime.Now;
        var tx = new StockTransaction { Number = await NextNumberAsync(StockTxType.ConsumeReturn, now), Date = now, Type = StockTxType.ConsumeReturn, WarehouseId = source.WarehouseId, EncounterId = source.EncounterId, Note = $"Hoàn trả phiếu {source.Number}", CreatedById = _me.Id };
        foreach (var l in source.Lines)
        {
            l.DrugLot!.Quantity += -l.Quantity;
            tx.Lines.Add(new StockTransactionLine { DrugId = l.DrugId, DrugLot = l.DrugLot, LotNo = l.LotNo, ExpiryDate = l.ExpiryDate, Quantity = -l.Quantity, UnitCost = l.UnitCost });
        }
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
    }

    public async Task<StockTransaction> TransferAsync(int fromId, int toId, IReadOnlyCollection<QtyLineInput> lines, string? note)
    {
        if (fromId == toId) throw new BusinessException(L("Kho xuất và kho nhập phải khác nhau."));
        var items = lines.Where(l => l.Quantity > 0).GroupBy(l => l.DrugId).Select(g => new QtyLineInput(g.Key, g.Sum(x => x.Quantity))).ToList();
        if (!items.Any()) throw new BusinessException(L("Nhập số lượng chuyển."));
        var ids = items.Select(i => i.DrugId).ToList();
        var drugs = await _db.Drugs.Where(d => ids.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
        var now = DateTime.Now;
        var outTx = new StockTransaction { Number = await NextNumberAsync(StockTxType.TransferOut, now), Date = now, Type = StockTxType.TransferOut, WarehouseId = fromId, CounterWarehouseId = toId, Note = note, CreatedById = _me.Id };
        _db.StockTransactions.Add(outTx);
        await _db.SaveChangesAsync();
        var inTx = new StockTransaction { Number = await NextNumberAsync(StockTxType.TransferIn, now), Date = now, Type = StockTxType.TransferIn, WarehouseId = toId, CounterWarehouseId = fromId, Note = $"Nhận từ phiếu {outTx.Number}", CreatedById = _me.Id };
        foreach (var i in items)
        {
            foreach (var (lot, q) in await TakeFefoAsync(fromId, i.DrugId, i.Quantity, drugs[i.DrugId].Name))
            {
                outTx.Lines.Add(new StockTransactionLine { DrugId = i.DrugId, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = -q, UnitCost = lot.UnitCost });
                var dest = await GetOrCreateLotAsync(toId, i.DrugId, lot.LotNo, lot.ExpiryDate, lot.UnitCost);
                dest.Quantity += q;
                inTx.Lines.Add(new StockTransactionLine { DrugId = i.DrugId, DrugLot = dest, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = q, UnitCost = lot.UnitCost });
                await _db.SaveChangesAsync();
            }
        }
        _db.StockTransactions.Add(inTx);
        await _db.SaveChangesAsync();
        return outTx;
    }

    /// <summary>
    /// Cấp phát đơn thuốc. Đơn ngoại trú chỉ cấp khi hồ sơ đã thanh toán; y lệnh nội trú cấp ngay khi hồ sơ còn điều trị.
    /// </summary>
    public async Task<StockTransaction> DispenseAsync(Prescription rx)
    {
        if (rx.Status != PrescriptionStatus.Pending) throw new BusinessException(L("Đơn không ở trạng thái chờ cấp phát."));
        var enc = rx.Encounter ?? await _db.Encounters.FindAsync(rx.EncounterId) ?? throw new BusinessException(L("Không tìm thấy hồ sơ."));
        if (rx.Type == PrescriptionType.Outpatient && enc.Status != EncounterStatus.Settled)
            throw new BusinessException(L("Đơn ngoại trú chỉ cấp phát sau khi người bệnh đã thanh toán tại thu ngân."));
        if (rx.Type == PrescriptionType.Inpatient && enc.Status != EncounterStatus.Admitted)
            throw new BusinessException(L("Người bệnh không còn điều trị nội trú."));
        var now = DateTime.Now;
        // Cấp cứu không chờ duyệt: yêu cầu vẫn nằm trong danh sách để duyệt hồi cứu
        if (!enc.IsEmergency)
            foreach (var it in rx.Items)
            {
                var item = it.Drug ?? await _db.Drugs.FindAsync(it.DrugId);
                if (item!.AntibioticTier != AntibioticService.Restricted) continue;
                var own = await _db.AntibioticRequests.FirstOrDefaultAsync(r => r.PrescriptionId == rx.Id && r.DrugId == it.DrugId);
                var since = rx.PrescribedAt.AddDays(-7);
                var approved = own != null ? own.Status == AntibioticStatus.Approved
                    : await _db.AntibioticRequests.AnyAsync(r => r.DrugId == it.DrugId && r.Prescription!.EncounterId == rx.EncounterId && r.Status == AntibioticStatus.Approved && r.ReviewedAt >= since);
                if (!approved) throw new BusinessException(L("Kháng sinh {0} chưa được duyệt, chưa cấp phát được.", item.Name));
            }
        var type = rx.Type == PrescriptionType.Outpatient ? StockTxType.DispenseOutpatient : StockTxType.DispenseInpatient;
        var tx = new StockTransaction { Number = await NextNumberAsync(type, now), Date = now, Type = type, WarehouseId = rx.WarehouseId, PrescriptionId = rx.Id, Note = $"Cấp phát {rx.Number}", CreatedById = _me.Id };
        foreach (var it in rx.Items)
        {
            var drug = it.Drug ?? await _db.Drugs.FindAsync(it.DrugId);
            foreach (var (lot, q) in await TakeFefoAsync(rx.WarehouseId, it.DrugId, it.Quantity, drug!.Name))
                tx.Lines.Add(new StockTransactionLine { DrugId = it.DrugId, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = -q, UnitCost = lot.UnitCost });
        }
        _db.StockTransactions.Add(tx);
        rx.Status = PrescriptionStatus.Dispensed; rx.DispensedAt = now; rx.DispensedById = _me.Id;
        await _db.SaveChangesAsync();
        return tx;
    }

    /// <summary>Kiểm kê: điều chỉnh tồn một lô theo số thực tế</summary>
    public async Task AdjustAsync(int lotId, decimal counted, string? note)
    {
        if (counted < 0) throw new BusinessException(L("Số lượng kiểm kê không được âm."));
        if (string.IsNullOrWhiteSpace(note)) throw new BusinessException(L("Nhập lý do điều chỉnh."));
        var lot = await _db.DrugLots.FindAsync(lotId) ?? throw new BusinessException(L("Không tìm thấy lô."));
        var diff = counted - lot.Quantity;
        if (diff == 0) throw new BusinessException(L("Số kiểm kê bằng tồn sổ sách."));
        var now = DateTime.Now;
        var tx = new StockTransaction { Number = await NextNumberAsync(StockTxType.Adjust, now), Date = now, Type = StockTxType.Adjust, WarehouseId = lot.WarehouseId, Note = note, CreatedById = _me.Id };
        tx.Lines.Add(new StockTransactionLine { DrugId = lot.DrugId, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = diff, UnitCost = lot.UnitCost });
        lot.Quantity = counted;
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
    }

    /// <summary>Xuất hủy toàn bộ lô (hết hạn, hỏng)</summary>
    public async Task DisposeAsync(int lotId, string? note)
    {
        var lot = await _db.DrugLots.FindAsync(lotId) ?? throw new BusinessException(L("Không tìm thấy lô."));
        if (lot.Quantity <= 0) throw new BusinessException(L("Lô không còn tồn."));
        var now = DateTime.Now;
        var tx = new StockTransaction { Number = await NextNumberAsync(StockTxType.Disposal, now), Date = now, Type = StockTxType.Disposal, WarehouseId = lot.WarehouseId, Note = note ?? "Hủy thuốc hết hạn", CreatedById = _me.Id };
        tx.Lines.Add(new StockTransactionLine { DrugId = lot.DrugId, DrugLot = lot, LotNo = lot.LotNo, ExpiryDate = lot.ExpiryDate, Quantity = -lot.Quantity, UnitCost = lot.UnitCost });
        lot.Quantity = 0;
        _db.StockTransactions.Add(tx);
        await _db.SaveChangesAsync();
    }
}

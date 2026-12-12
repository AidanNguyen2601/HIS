using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Models;
using HIS.Web.Models.Entities;
using HIS.Web.Services;
using HIS.Web.ViewModels;

namespace HIS.Web.Controllers;

public class HomeController : Controller
{
    private readonly HisDbContext _db;
    private readonly HisSettings _cfg;
    public HomeController(HisDbContext db, IOptions<HisSettings> cfg) { _db = db; _cfg = cfg.Value; }

    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var vm = new DashboardViewModel
        {
            ReceivedToday = await _db.Encounters.CountAsync(e => e.ReceivedAt >= today && e.Status != EncounterStatus.Cancelled),
            Waiting = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.Waiting),
            InExam = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.InExam),
            Inpatients = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.Admitted),
            BedsTotal = await _db.Beds.CountAsync(b => b.IsActive),
            BedsOccupied = await _db.BedAssignments.CountAsync(a => a.ToAt == null),
            PendingCls = await _db.OrderItems.CountAsync(i => (i.Status == OrderItemStatus.Ordered || i.Status == OrderItemStatus.InProgress) && i.ServiceOrder!.Encounter!.Status != EncounterStatus.Cancelled),
            PendingRx = await _db.Prescriptions.CountAsync(p => p.Status == PrescriptionStatus.Pending),
            AwaitingPayment = await _db.Encounters.CountAsync(e => e.Status == EncounterStatus.ExamDone || e.Status == EncounterStatus.Discharged),
            CollectedToday = (await _db.Payments.Where(p => p.PaidAt >= today && !p.IsCancelled).Select(p => new { p.Kind, p.Amount }).ToListAsync())
                .Sum(p => p.Kind == PaymentKind.Refund ? -p.Amount : p.Amount),
            RevenueMonth = await _db.Encounters.Where(e => e.Status == EncounterStatus.Settled && e.SettledAt >= monthStart).SumAsync(e => e.TotalCost),
            InsuranceMonth = await _db.Encounters.Where(e => e.Status == EncounterStatus.Settled && e.SettledAt >= monthStart).SumAsync(e => e.InsurancePays),
        };
        var limit = today.AddDays(_cfg.NearExpiryDays);
        vm.NearExpiryLots = await _db.DrugLots.CountAsync(l => l.Quantity > 0 && l.ExpiryDate <= limit);
        var stock = (await _db.DrugLots.Where(l => l.ExpiryDate >= today).Select(l => new { l.DrugId, l.Quantity }).ToListAsync())
            .GroupBy(x => x.DrugId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        vm.LowStockDrugs = (await _db.Drugs.Where(d => d.IsActive && d.MinStock > 0).Select(d => new { d.Id, d.MinStock }).ToListAsync())
            .Count(d => stock.GetValueOrDefault(d.Id) < d.MinStock);
        vm.ByRoom = (await _db.Encounters.Where(e => e.ReceivedAt >= today && e.Status != EncounterStatus.Cancelled && e.ExamRoomId != null)
                .Select(e => e.ExamRoom!.Name).ToListAsync())
            .GroupBy(x => x).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ToList();
        var from7 = today.AddDays(-6);
        var settled = await _db.Encounters.Where(e => e.Status == EncounterStatus.Settled && e.SettledAt >= from7)
            .Select(e => new { e.SettledAt, e.TotalCost }).ToListAsync();
        vm.Last7Days = Enumerable.Range(0, 7).Select(i => from7.AddDays(i))
            .Select(d => (d.ToString("dd/MM"), settled.Where(s => s.SettledAt!.Value.Date == d).Sum(s => s.TotalCost))).ToList();
        vm.TopIcd = (await _db.Encounters.Where(e => e.ReceivedAt >= monthStart && e.MainIcdId != null)
                .Select(e => e.MainIcd!.Code + " – " + e.MainIcd.Name).ToListAsync())
            .GroupBy(x => x).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).Take(8).ToList();
        return View(vm);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

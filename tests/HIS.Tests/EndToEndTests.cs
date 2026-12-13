using System.Text.RegularExpressions;
using Xunit;

namespace HIS.Tests;

/// <summary>Đi hết luồng nghiệp vụ qua HTTP trên dữ liệu gốc: ngoại trú, cảnh báo thuốc, nội trú, XML BHYT, kho, phân quyền</summary>
public class EndToEndTests : IClassFixture<WebApp>
{
    private readonly WebApp _app;
    private readonly List<string> _failures = new();
    public EndToEndTests(WebApp app) => _app = app;

    private void Check(bool ok, string what, Page? page = null)
    {
        if (ok) return;
        var alert = page == null ? "" : string.Join(" | ", page.Document.QuerySelectorAll(".alert, .validation-summary-errors").Select(a => a.TextContent.Trim()));
        _failures.Add(page == null ? what : $"{what} [{(int)page.Status} {page.Path}] {alert}");
    }

    private static int IdIn(Page page) => int.TryParse(Regex.Match(page.Path, @"/(?:Ticket|Details)/(\d+)").Groups[1].Value, out var id) ? id : 0;
    private static List<string> Ids(Page page, string pattern) => Regex.Matches(page.Raw, pattern).Select(m => m.Groups[1].Value).Distinct().ToList();
    private static string FirstValue(Page page, string selector) => page.Document.QuerySelector(selector)?.GetAttribute("value") ?? "";
    private static Dictionary<string, string> Options(Page page, string selector) =>
        page.Document.QuerySelectorAll(selector).Where(o => o.GetAttribute("value") is not (null or "0" or ""))
            .GroupBy(o => o.TextContent.Trim()).ToDictionary(g => g.Key, g => g.First().GetAttribute("value")!);
    private static string Pick(Dictionary<string, string> options, string prefix) => options.First(o => o.Key.StartsWith(prefix)).Value;

    [DbFact]
    public async Task Whole_patient_journey()
    {
        var year = DateTime.Today.Year;
        var reception = await _app.LoginAsync("tiepdon");
        var doctor = await _app.LoginAsync("bsnoi");
        var lab = await _app.LoginAsync("xetnghiem");
        var cashier = await _app.LoginAsync("thungan");
        var pharmacist = await _app.LoginAsync("duoc");

        // ---------- 1. Người bệnh thu phí ngoại trú
        var create = await reception.GetAsync("/Reception/Create");
        var room = FirstValue(create, "select[name=ExamRoomId] option");
        var service = FirstValue(create, "select[name=ExamServiceId] option");
        var page = await reception.PostAsync("/Reception/Create", "/Reception/Create",
            ("Patient.Id", "0"), ("Patient.FullName", "Võ Thị Test"), ("Patient.DateOfBirth", "1990-04-15"), ("Patient.Gender", "2"),
            ("Patient.Ethnicity", "Kinh"), ("Patient.Phone", "0911000111"), ("Patient.Address", "1 Test, TP.HCM"),
            ("Category", "Fee"), ("ExamRoomId", room), ("ExamServiceId", service), ("Reason", "Đau họng, sốt"));
        var feeVisit = IdIn(page);
        Check(feeVisit > 0 && page.Html.Contains("PHIẾU KHÁM BỆNH"), "tiếp đón thu phí", page);

        page = await reception.PostAsync("/Reception/Create", "/Reception/Create",
            ("Patient.Id", "0"), ("Patient.FullName", "Sai The"), ("Patient.DateOfBirth", "1980-01-01"), ("Patient.Gender", "1"),
            ("Category", "Bhyt"), ("CardNo", "XX123"), ("CardFacility", "79999"), ("CardTo", "2030-01-01"), ("ExamRoomId", room), ("ExamServiceId", service));
        Check(page.Html.Contains("không đúng định dạng") && page.Html.Contains("value=\"Sai The\""), "thẻ BHYT sai thì báo lỗi và giữ dữ liệu", page);
        Check(!(await reception.GetAsync("/Patients?q=Sai%20The")).Html.Contains("SAI THE</td>"), "tiếp đón lỗi thì không lưu bệnh nhân");

        var visit = $"/Encounter/Details/{feeVisit}";
        page = await doctor.PostAsync($"/Encounter/Exam/{feeVisit}", visit, ("reason", "Đau họng"), ("history", "Sốt 2 ngày"),
            ("examination", "Họng đỏ"), ("mainIcd", "J02.9 – Viêm họng cấp"), ("diagnosisText", "Viêm họng cấp"));
        Check(page.Html.Contains("Đã lưu thông tin khám"), "bác sĩ lưu khám và ICD", page);
        page = await doctor.PostAsync($"/Encounter/Vitals/{feeVisit}", visit, ("Pulse", "88"), ("Temperature", "38.5"), ("Systolic", "120"),
            ("Diastolic", "80"), ("Weight", "55"), ("Height", "160"));
        Check(page.Html.Contains("Đã ghi sinh hiệu"), "ghi sinh hiệu", page);

        var services = (await doctor.GetAsync(visit)).Document.QuerySelectorAll("label.svc-item")
            .ToDictionary(l => l.TextContent.Trim(), l => l.QuerySelector("input")!.GetAttribute("value")!);
        var cbc = services.First(s => s.Key.Contains("Tổng phân tích tế bào máu")).Value;
        var crp = services.First(s => s.Key.Contains("CRP")).Value;
        page = await doctor.PostAsync($"/Encounter/Order/{feeVisit}", visit, ("serviceIds", cbc), ("serviceIds", crp), ("note", ""));
        Check(page.Html.Contains("Đã tạo phiếu chỉ định") && page.Html.Contains("đóng tiền"), "chỉ định xét nghiệm và nhắc đóng tiền", page);

        var waiting = await lab.GetAsync("/Paraclinical?kind=lab");
        var items = Ids(waiting, @"/Paraclinical/Result/(\d+)");
        Check(items.Count >= 2 && waiting.Html.Contains("Chưa đóng tiền"), "kỹ thuật viên thấy chỉ định chưa đóng tiền", waiting);
        page = await lab.PostAsync($"/Paraclinical/Start/{items[0]}", "/Paraclinical?kind=lab");
        Check(page.Html.Contains("chưa đóng tiền"), "chặn thực hiện khi người bệnh thu phí chưa đóng", page);

        var billing = $"/Billing/Details/{feeVisit}";
        var charges = Ids(await cashier.GetAsync(billing), "name=\"chargeIds\" value=\"(\\d+)\"");
        page = await cashier.PostAsync($"/Billing/Prepay/{feeVisit}", billing,
            charges.Select(c => ("chargeIds", (string?)c)).Append(("method", "Cash")).ToArray());
        Check(page.Html.Contains("Đã thu") && page.Html.Contains("PHIẾU THU"), "thu trước dịch vụ cận lâm sàng", page);

        foreach (var item in items.Take(2))
        {
            var form = await lab.GetAsync($"/Paraclinical/Result/{item}");
            var parameters = Ids(form, "name=\"values\\[(\\d+)\\]\"");
            var samples = parameters.Count == 1 ? new[] { "25" } : new[] { "12.5", "4.5", "130", "40", "250", "80" };
            var fields = parameters.Zip(samples, (p, v) => ($"values[{p}]", (string?)v))
                .Append(("conclusion", "Bạch cầu tăng")).Append(("approve", "true")).ToArray();
            page = await lab.PostAsync($"/Paraclinical/Result/{item}", $"/Paraclinical/Result/{item}", fields);
            Check(page.Html.Contains("Đã duyệt kết quả"), $"nhập và duyệt kết quả {item}", page);
        }
        page = await doctor.GetAsync(visit + "?tab=orders");
        Check(page.Html.Contains("↑"), "bác sĩ thấy cờ vượt ngưỡng", page);

        var drugs = Options(await doctor.GetAsync(visit + "?tab=rx"), "#rxTable select option");
        page = await doctor.PostAsync($"/Encounter/Prescribe/{feeVisit}", visit,
            ("lines[0].DrugId", Pick(drugs, "Paracetamol 500mg")), ("lines[0].Quantity", "10"), ("lines[0].Dosage", "Uống 1 viên khi sốt"),
            ("lines[1].DrugId", Pick(drugs, "Amoxicillin 500mg")), ("lines[1].Quantity", "14"), ("lines[1].Dosage", "Sáng 1, tối 1"), ("days", "7"), ("note", ""));
        Check(page.Html.Contains("Đã kê đơn thuốc"), "kê đơn ngoại trú", page);
        page = await doctor.PostAsync($"/Encounter/Finish/{feeVisit}", visit, ("result", "Improved"), ("dischargeType", "Normal"),
            ("conclusion", "Viêm họng cấp"), ("advice", "Tái khám sau 7 ngày"));
        Check(page.Html.Contains("Đã kết thúc khám"), "kết thúc khám", page);
        page = await doctor.PostAsync($"/Encounter/Order/{feeVisit}", visit, ("serviceIds", cbc));
        Check(page.Html.Contains("đã kết thúc"), "không chỉ định thêm sau khi kết thúc khám", page);

        page = await pharmacist.GetAsync("/Pharmacy?type=out");
        Check(page.Html.Contains("Chờ người bệnh thanh toán"), "đơn ngoại trú chờ thanh toán", page);
        page = await cashier.PostAsync($"/Billing/Settle/{feeVisit}", billing, ("method", "Cash"));
        Check(page.Html.Contains("Đã quyết toán"), "quyết toán ngoại trú thu phí", page);
        var prescriptions = Ids(await pharmacist.GetAsync("/Pharmacy?type=out"), @"/Pharmacy/Dispense/(\d+)");
        page = await pharmacist.PostAsync($"/Pharmacy/Dispense/{prescriptions.FirstOrDefault()}", "/Pharmacy?type=out");
        Check(page.Html.Contains("Đã cấp phát"), "cấp phát sau thanh toán", page);
        page = await doctor.PostAsync($"/Encounter/Prescribe/{feeVisit}", visit,
            ("lines[0].DrugId", Pick(drugs, "Paracetamol 500mg")), ("lines[0].Quantity", "1"), ("lines[0].Dosage", "x"), ("days", "1"));
        Check(page.Html.Contains("đã kết thúc") || page.Html.Contains("khóa"), "hồ sơ đã thanh toán bị khóa", page);

        // ---------- 2. Dị ứng, BHYT không đúng tuyến
        var found = await reception.GetAsync("/Patients?q=" + Uri.EscapeDataString("TRẦN THỊ BÌNH"));
        var binh = Ids(found, @"/Patients/Details/(\d+)").First();
        page = await reception.PostAsync("/Reception/Create", $"/Reception/Create?patientId={binh}",
            ("Patient.Id", binh), ("Patient.FullName", "Trần Thị Bình"), ("Patient.DateOfBirth", "1985-11-02"), ("Patient.Gender", "2"),
            ("Patient.IdentityNo", "079185004567"), ("Patient.Allergies", "Amoxicillin (nổi mề đay)"),
            ("Category", "Bhyt"), ("CardNo", "DN4797923456789"), ("CardFacility", "79024"), ("CardFrom", $"{year}-01-01"), ("CardTo", $"{year}-12-31"),
            ("IsRightRoute", "false"), ("ExamRoomId", room), ("ExamServiceId", service), ("Reason", "Ho"));
        var offRoute = IdIn(page);
        Check(offRoute > 0, "tiếp đón BHYT không đúng tuyến", page);
        var second = $"/Encounter/Details/{offRoute}";
        await doctor.PostAsync($"/Encounter/Exam/{offRoute}", second, ("mainIcd", "J20.9"), ("diagnosisText", "Viêm phế quản cấp"));
        page = await doctor.PostAsync($"/Encounter/Prescribe/{offRoute}", second,
            ("lines[0].DrugId", Pick(drugs, "Augmentin")), ("lines[0].Quantity", "10"), ("lines[0].Dosage", "Sáng 1 tối 1"), ("days", "5"));
        Check(page.Html.Contains("DỊ ỨNG") && page.Html.Contains("Tôi đã xem cảnh báo") && !page.Html.Contains("Đã kê"), "cảnh báo dị ứng, chưa lưu đơn", page);
        await doctor.PostAsync($"/Encounter/Finish/{offRoute}", second, ("result", "Improved"), ("dischargeType", "Normal"));
        page = await cashier.GetAsync($"/Billing/Details/{offRoute}");
        Check(page.Html.Contains("Mức hưởng áp dụng</td><td class=\"num\">0%"), "ngoại trú không đúng tuyến hưởng 0%", page);
        await cashier.PostAsync($"/Billing/Settle/{offRoute}", $"/Billing/Details/{offRoute}", ("method", "Cash"));

        // ---------- 3. BHYT nội trú
        found = await reception.GetAsync("/Patients?q=" + Uri.EscapeDataString("NGUYỄN VĂN AN"));
        var an = Ids(found, @"/Patients/Details/(\d+)").First();
        page = await reception.PostAsync("/Reception/Create", $"/Reception/Create?patientId={an}",
            ("Patient.Id", an), ("Patient.FullName", "Nguyễn Văn An"), ("Patient.DateOfBirth", "1962-05-14"), ("Patient.Gender", "1"),
            ("Patient.IdentityNo", "079062001234"), ("Category", "Bhyt"), ("CardNo", "HT3797912345678"), ("CardFacility", "79999"),
            ("CardFrom", $"{year}-01-01"), ("CardTo", $"{year + 1}-12-31"), ("IsRightRoute", "true"), ("ExamRoomId", room), ("ExamServiceId", service), ("Reason", "Khó thở, sốt"));
        var inpatient = IdIn(page);
        Check(inpatient > 0, "tiếp đón BHYT đúng tuyến", page);
        page = await reception.PostAsync("/Reception/Create", $"/Reception/Create?patientId={an}",
            ("Patient.Id", an), ("Patient.FullName", "Nguyễn Văn An"), ("Patient.DateOfBirth", "1962-05-14"), ("Patient.Gender", "1"),
            ("Patient.IdentityNo", "079062001234"), ("Category", "Fee"), ("ExamRoomId", room), ("ExamServiceId", service));
        Check(page.Html.Contains("chưa kết thúc"), "chặn tiếp đón trùng", page);

        var third = $"/Encounter/Details/{inpatient}";
        await doctor.PostAsync($"/Encounter/Exam/{inpatient}", third, ("mainIcd", "J18.9"), ("secondaryIcds", "I10"), ("diagnosisText", "Viêm phổi / THA"));
        await doctor.PostAsync($"/Encounter/Order/{inpatient}", third, ("serviceIds", services.First(s => s.Key.Contains("X-quang ngực")).Value));
        var internalWard = Options(await doctor.GetAsync(third), "form[action*=Admit] select[name=departmentId] option").First(o => o.Key.Contains("Nội")).Value;
        page = await doctor.PostAsync($"/Encounter/Admit/{inpatient}", third, ("departmentId", internalWard), ("reason", "Viêm phổi"));
        Check(page.Html.Contains("điều trị nội trú"), "chỉ định nhập viện", page);

        var wardDoctor = await _app.LoginAsync("bsnoitru");
        var bed = FirstValue(await wardDoctor.GetAsync(third + "?tab=treatment"), "form[action*=AssignBed] select option");
        page = await wardDoctor.PostAsync($"/Encounter/AssignBed/{inpatient}", third, ("bedId", bed));
        Check(page.Html.Contains("Đã xếp giường"), "xếp giường", page);
        page = await cashier.PostAsync($"/Billing/Deposit/{inpatient}", $"/Billing/Details/{inpatient}", ("amount", "2000000"), ("method", "Cash"));
        Check(page.Html.Contains("tạm ứng"), "thu tạm ứng", page);
        page = await wardDoctor.PostAsync($"/Encounter/Prescribe/{inpatient}", third,
            ("lines[0].DrugId", Pick(drugs, "Warfarin")), ("lines[0].Quantity", "1"), ("lines[0].Dosage", "1 viên tối"),
            ("lines[1].DrugId", Pick(drugs, "Aspirin")), ("lines[1].Quantity", "1"), ("lines[1].Dosage", "1 viên sáng"), ("days", "1"));
        Check(page.Html.Contains("Tương tác nghiêm trọng"), "cảnh báo tương tác thuốc", page);
        page = await wardDoctor.PostAsync($"/Encounter/Prescribe/{inpatient}", third,
            ("lines[0].DrugId", Pick(drugs, "Ceftriaxon")), ("lines[0].Quantity", "2"), ("lines[0].Dosage", "Tiêm TM 1g x 2 lần"),
            ("lines[1].DrugId", Pick(drugs, "Natri clorid")), ("lines[1].Quantity", "2"), ("lines[1].Dosage", "Truyền TM XL giọt/phút"), ("days", "1"), ("note", "Viêm phổi"));
        Check(page.Html.Contains("Đã kê y lệnh thuốc"), "ra y lệnh thuốc nội trú", page);
        page = await wardDoctor.PostAsync($"/Encounter/Note/{inpatient}", third, ("progress", "Tỉnh, sốt 38 độ"), ("orders", "Theo dõi M, T, HA"));
        Check(page.Html.Contains("Đã ghi phiếu điều trị"), "ghi phiếu điều trị", page);
        var orders = Ids(await pharmacist.GetAsync("/Pharmacy?type=in"), @"/Pharmacy/Dispense/(\d+)");
        page = await pharmacist.PostAsync($"/Pharmacy/Dispense/{orders.FirstOrDefault()}", "/Pharmacy?type=in");
        Check(page.Html.Contains("Đã cấp phát"), "cấp phát y lệnh nội trú", page);

        page = await wardDoctor.PostAsync($"/Encounter/Discharge/{inpatient}", third, ("result", "Improved"), ("dischargeType", "Normal"), ("treatmentMethod", "Nội khoa"));
        Check(page.Html.Contains("chưa có kết quả"), "chặn ra viện khi còn chỉ định chưa có kết quả", page);
        var imaging = await _app.LoginAsync("cdha");
        var film = Ids(await imaging.GetAsync("/Paraclinical?kind=imaging"), @"/Paraclinical/Result/(\d+)").First();
        page = await imaging.PostAsync($"/Paraclinical/Result/{film}", $"/Paraclinical/Result/{film}",
            ("resultText", "Đám mờ đáy phổi phải"), ("conclusion", "Viêm phổi thùy dưới phải"), ("approve", "true"));
        Check(page.Html.Contains("Đã duyệt"), "trả kết quả chẩn đoán hình ảnh", page);
        page = await wardDoctor.PostAsync($"/Encounter/Discharge/{inpatient}", third, ("result", "Improved"), ("dischargeType", "Normal"),
            ("treatmentMethod", "Kháng sinh, truyền dịch"), ("conclusion", "Ổn định"));
        Check(page.Html.Contains("Đã cho ra viện"), "ra viện", page);

        var final = $"/Billing/Details/{inpatient}";
        page = await cashier.GetAsync(final);
        Check(page.Html.Contains("Ngày giường bệnh Nội khoa"), "bảng kê có ngày giường", page);
        Check(page.Html.Contains("Mức hưởng áp dụng</td><td class=\"num\">95%") || page.Html.Contains("Mức hưởng áp dụng</td><td class=\"num\">100%"), "mức hưởng HT3", page);
        Check(page.Html.Contains("Phải hoàn trả"), "tạm ứng lớn hơn phần phải trả", page);
        page = await cashier.PostAsync($"/Billing/Settle/{inpatient}", final, ("method", "Cash"));
        Check(page.Html.Contains("PHIẾU CHI"), "quyết toán và lập phiếu chi hoàn ứng", page);
        page = await cashier.PostAsync($"/Billing/Unlock/{inpatient}", final, ("reason", "Kiểm tra mở khóa"));
        Check(page.Html.Contains("Đã mở khóa"), "mở khóa hồ sơ", page);
        page = await cashier.PostAsync($"/Billing/Settle/{inpatient}", final, ("method", "Cash"));
        Check(page.Html.Contains("Đã quyết toán"), "quyết toán lại", page);

        // ---------- 4. XML giám định
        var insurance = await _app.LoginAsync("giamdinh");
        page = await insurance.PostAsync("/Insurance/Create", "/Insurance", ("year", $"{year}"), ("month", $"{DateTime.Today.Month}"));
        Check(page.Html.Contains("Đã tạo lô") && page.Html.Contains("XML1") && page.Html.Contains("XML3"), "lập lô XML", page);
        var batch = Ids(page, @"/Insurance/Download/(\d+)").FirstOrDefault();
        var xml = await insurance.GetAsync($"/Insurance/Download/{batch}");
        Check(xml.Raw.TrimStart('\uFEFF').StartsWith("<?xml") && xml.Raw.Contains("<GIAMDINHHS>"), "tải tệp GIAMDINHHS");
        page = await cashier.PostAsync($"/Billing/Unlock/{inpatient}", final, ("reason", "thử"));
        Check(page.Html.Contains("lô XML"), "chặn mở khóa hồ sơ đã vào lô XML", page);

        // ---------- 5. Kho dược
        var transfer = await pharmacist.GetAsync("/Pharmacy/Transfer");
        page = await pharmacist.PostAsync("/Pharmacy/Transfer", "/Pharmacy/Transfer",
            ("fromId", FirstValue(transfer, "input[name=fromId]")), ("toId", FirstValue(transfer, "select[name=toId] option")), ("note", "kiểm thử"),
            ("lines[0].DrugId", Options(transfer, "#trTable select option").First().Value), ("lines[0].Quantity", "10"));
        Check(page.Html.Contains("Đã chuyển kho"), "chuyển kho", page);
        var receipt = await pharmacist.GetAsync("/Pharmacy/Receipt");
        (string, string?)[] Lot(string expiry) => new (string, string?)[]
        {
            ("warehouseId", FirstValue(receipt, "select[name=warehouseId] option")),
            ("supplierId", Options(receipt, "select[name=supplierId] option").First().Value), ("invoiceNo", "HD9"),
            ("lines[0].DrugId", Options(receipt, "#rcTable select option").Skip(1).First().Value), ("lines[0].LotNo", "t1"),
            ("lines[0].ExpiryDate", expiry), ("lines[0].Quantity", "100"), ("lines[0].UnitCost", "500"),
        };
        page = await pharmacist.PostAsync("/Pharmacy/Receipt", "/Pharmacy/Receipt", Lot("2020-01-01"));
        Check(page.Html.Contains("hạn dùng phải sau") && page.Html.Contains("value=\"t1\""), "nhập lô hết hạn thì báo lỗi, giữ dữ liệu", page);
        page = await pharmacist.PostAsync("/Pharmacy/Receipt", "/Pharmacy/Receipt", Lot($"{year + 3}-01-01"));
        Check(page.Html.Contains("Đã nhập kho"), "nhập kho từ nhà cung cấp", page);

        // ---------- 6. Phân quyền
        page = await reception.GetAsync("/Billing");
        Check(page.Path.Contains("AccessDenied"), "tiếp đón không vào được thu ngân", page);
        page = await doctor.GetAsync("/Users");
        Check(page.Path.Contains("AccessDenied"), "bác sĩ không vào được quản trị người dùng", page);

        Assert.True(_failures.Count == 0, $"{_failures.Count} bước không đạt:\n - " + string.Join("\n - ", _failures));
    }
}

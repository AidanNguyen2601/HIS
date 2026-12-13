using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using HIS.Web.Data;
using HIS.Web.Infrastructure;
using HIS.Web.Models.Entities;
using HIS.Web.Services;

namespace HIS.Web.Controllers;

/// <summary>Khóa riêng cho FHIR (đọc được toàn bộ bệnh án), để trống = tắt</summary>
public class FhirKeyFilter : IAuthorizationFilter
{
    private readonly HisSettings _cfg;
    public FhirKeyFilter(IOptions<HisSettings> cfg) => _cfg = cfg.Value;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (string.IsNullOrWhiteSpace(_cfg.FhirApiKey)) { context.Result = new NotFoundResult(); return; }
        var given = context.HttpContext.Request.Headers["X-Api-Key"].ToString();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(_cfg.FhirApiKey))))
            context.Result = FhirController.Outcome(401, "login", "Thiếu hoặc sai khóa X-Api-Key.");
    }
}

/// <summary>
/// HL7 FHIR R4, chỉ đọc, một tập con: Patient, Encounter, Condition, Observation, MedicationRequest, DiagnosticReport.
/// Dữ liệu lâm sàng bắt buộc lọc theo patient (không cho tải hàng loạt); mọi lần đọc đều ghi nhật ký.
/// </summary>
[AllowAnonymous, ServiceFilter(typeof(FhirKeyFilter))]
[Route("fhir")]
public class FhirController : Controller
{
    private const int Limit = 200;
    private const string Loinc = "http://loinc.org";
    private const string Ucum = "http://unitsofmeasure.org";
    private readonly HisDbContext _db;
    private readonly AuditService _audit;
    private readonly HisSettings _cfg;
    public FhirController(HisDbContext db, AuditService audit, IOptions<HisSettings> cfg) { _db = db; _audit = audit; _cfg = cfg.Value; }

    // ------------------------------------------------------------ Tiện ích
    private static ContentResult Fhir(JsonNode node, int status = 200) =>
        new() { Content = node.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), ContentType = "application/fhir+json; charset=utf-8", StatusCode = status };

    public static ContentResult Outcome(int status, string code, string message) => Fhir(new JsonObject
    {
        ["resourceType"] = "OperationOutcome",
        ["issue"] = new JsonArray(new JsonObject { ["severity"] = "error", ["code"] = code, ["diagnostics"] = message })
    }, status);

    private static JsonNode? Node(object? o) => o == null ? null : JsonSerializer.SerializeToNode(o);

    /// <summary>Bỏ các trường rỗng: FHIR không cho phép null hay mảng rỗng</summary>
    private static JsonObject Resource(string type, string id, params (string Name, JsonNode? Value)[] fields)
    {
        var r = new JsonObject { ["resourceType"] = type, ["id"] = id };
        foreach (var (name, value) in fields)
            if (value != null && !(value is JsonArray { Count: 0 })) r[name] = value;
        return r;
    }

    private static string When(DateTime t) => new DateTimeOffset(t, TimeZoneInfo.Local.GetUtcOffset(t)).ToString("yyyy-MM-ddTHH:mm:sszzz");
    private static JsonNode Ref(string type, int id) => Node(new { reference = $"{type}/{id}" })!;
    private static JsonNode Concept(string system, string code, string display) => Node(new { coding = new[] { new { system, code, display } }, text = display })!;

    private ContentResult Bundle(IEnumerable<JsonObject> resources)
    {
        var list = resources.ToList();
        var root = $"{Request.Scheme}://{Request.Host}/fhir";
        var entries = new JsonArray(list.Select(r => (JsonNode)new JsonObject { ["fullUrl"] = $"{root}/{r["resourceType"]}/{r["id"]}", ["resource"] = r }).ToArray());
        var bundle = new JsonObject { ["resourceType"] = "Bundle", ["type"] = "searchset", ["total"] = list.Count };
        if (list.Count > 0) bundle["entry"] = entries;
        return Fhir(bundle);
    }

    private Task LogAsync(string what, int? patientId) => _audit.LogAsync("Đọc qua FHIR", what, null, patientId, Request.QueryString.Value);

    /// <summary>patient=12 hoặc patient=Patient/12</summary>
    private static int? PatientId(string? value) => int.TryParse((value ?? "").Replace("Patient/", ""), out var id) ? id : null;

    private static ContentResult NeedPatient() => Outcome(400, "required", "Bắt buộc tham số patient.");

    // ------------------------------------------------------------ Khả năng
    [HttpGet("metadata")]
    public IActionResult Metadata()
    {
        object R(string type, params string[] search) => new
        {
            type, interaction = type is "Patient" or "Encounter" ? new[] { new { code = "read" }, new { code = "search-type" } } : new[] { new { code = "search-type" } },
            searchParam = search.Select(s => new { name = s, type = s == "patient" ? "reference" : "token" })
        };
        return Fhir(Node(new
        {
            resourceType = "CapabilityStatement", status = "draft", date = DateTime.Today.ToString("yyyy-MM-dd"), kind = "instance", fhirVersion = "4.0.1",
            format = new[] { "application/fhir+json" }, software = new { name = "HIS" }, implementation = new { description = _cfg.HospitalName },
            rest = new[] { new { mode = "server", resource = new[] {
                R("Patient", "_id", "identifier"), R("Encounter", "patient"), R("Condition", "patient"), R("Observation", "patient", "category"),
                R("MedicationRequest", "patient"), R("DiagnosticReport", "patient"), R("Immunization", "patient"), R("AllergyIntolerance", "patient") } } }
        })!);
    }

    // ------------------------------------------------------------ Patient
    private const string VnCccd = "http://fhir.hl7.org.vn/core/sid/cccd";
    private const string VnBhyt = "http://fhir.hl7.org.vn/core/sid/bhyt";
    private const string VnIdentifierTypes = "http://fhir.hl7.org.vn/core/CodeSystem/vn-identifier-type-cs";

    /// <summary>Mã bệnh án (MR) dùng bảng mã quốc tế v2-0203; CCCD, BHYT dùng bảng mã của VN Core</summary>
    private static object Identifier(string code, string system, string value) => new
    {
        type = new { coding = new[] { new { system = code == "MR" ? "http://terminology.hl7.org/CodeSystem/v2-0203" : VnIdentifierTypes, code } } },
        system, value
    };

    private JsonObject ToPatient(Patient p)
    {
        // Loại và hệ định danh theo dự thảo VN Core (IG 0.10.0); chưa đối chiếu toàn bộ hồ sơ nên không khai meta.profile
        var identifiers = new List<object> { Identifier("MR", "urn:his:patient-code", p.Code) };
        if (!string.IsNullOrEmpty(p.IdentityNo))
            identifiers.Add(p.IdentityNo.Length == 12 && p.IdentityNo.All(char.IsAsciiDigit)
                ? Identifier("CCCD", VnCccd, p.IdentityNo)
                : new { system = "urn:vn:national-id", value = p.IdentityNo });
        if (!string.IsNullOrEmpty(p.InsuranceCardNo)) identifiers.Add(Identifier("BHYT", VnBhyt, p.InsuranceCardNo));
        return Resource("Patient", p.Id.ToString(),
            ("identifier", Node(identifiers)),
            ("name", Node(new[] { new { text = p.FullName } })),
            ("gender", p.Gender == Gender.Male ? "male" : p.Gender == Gender.Female ? "female" : "unknown"),
            ("birthDate", p.DateOfBirth.Iso()),
            ("telecom", string.IsNullOrEmpty(p.Phone) ? null : Node(new[] { new { system = "phone", value = p.Phone } })),
            ("address", string.IsNullOrEmpty(p.Address) ? null : Node(new[] { new { text = p.Address } })));
    }

    [HttpGet("Patient/{id:int}")]
    public async Task<IActionResult> GetPatient(int id)
    {
        var p = await _db.Patients.FindAsync(id);
        if (p == null) return Outcome(404, "not-found", "Không có Patient này.");
        await LogAsync("Patient", id);
        return Fhir(ToPatient(p));
    }

    [HttpGet("Patient")]
    public async Task<IActionResult> SearchPatient([FromQuery(Name = "_id")] int? id, string? identifier)
    {
        var value = identifier?.Split('|').Last().Trim();
        if (id == null && string.IsNullOrEmpty(value)) return Outcome(400, "required", "Bắt buộc _id hoặc identifier.");
        var list = await _db.Patients.Where(p => p.MergedIntoId == null).Where(p => (id != null && p.Id == id) || (value != null && (p.Code == value || p.IdentityNo == value || p.InsuranceCardNo == value)))
            .OrderBy(p => p.Id).Take(Limit).ToListAsync();
        await LogAsync("Patient", list.Count == 1 ? list[0].Id : null);
        return Bundle(list.Select(ToPatient));
    }

    // ------------------------------------------------------------ Encounter
    private static JsonObject ToEncounter(Encounter e) => Resource("Encounter", e.Id.ToString(),
        ("identifier", Node(new[] { new { system = "urn:his:encounter", value = e.Number } })),
        ("status", e.Status switch { EncounterStatus.Waiting => "arrived", EncounterStatus.InExam or EncounterStatus.Admitted => "in-progress", EncounterStatus.Cancelled => "cancelled", _ => "finished" }),
        ("class", Node(new { system = "http://terminology.hl7.org/CodeSystem/v3-ActCode", code = e.Type == EncounterType.Inpatient ? "IMP" : e.IsEmergency ? "EMER" : "AMB" })),
        ("subject", Ref("Patient", e.PatientId)),
        ("period", e.EndedAt == null ? Node(new { start = When(e.ReceivedAt) }) : Node(new { start = When(e.ReceivedAt), end = When(e.EndedAt.Value) })));

    [HttpGet("Encounter/{id:int}")]
    public async Task<IActionResult> GetEncounter(int id)
    {
        var e = await _db.Encounters.FindAsync(id);
        if (e == null) return Outcome(404, "not-found", "Không có Encounter này.");
        await LogAsync("Encounter", e.PatientId);
        return Fhir(ToEncounter(e));
    }

    [HttpGet("Encounter")]
    public async Task<IActionResult> SearchEncounter(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var list = await _db.Encounters.Where(e => e.PatientId == pid).OrderByDescending(e => e.ReceivedAt).Take(Limit).ToListAsync();
        await LogAsync("Encounter", pid);
        return Bundle(list.Select(ToEncounter));
    }

    // ------------------------------------------------------------ Condition
    [HttpGet("Condition")]
    public async Task<IActionResult> SearchCondition(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var list = await _db.Encounters.Include(e => e.MainIcd).Where(e => e.PatientId == pid && e.MainIcdId != null && e.Status != EncounterStatus.Cancelled)
            .OrderByDescending(e => e.ReceivedAt).Take(Limit).ToListAsync();
        await LogAsync("Condition", pid);
        return Bundle(list.Select(e => Resource("Condition", $"enc{e.Id}-main",
            ("category", Node(new[] { new { coding = new[] { new { system = "http://terminology.hl7.org/CodeSystem/condition-category", code = "encounter-diagnosis" } } } })),
            ("code", Concept("http://hl7.org/fhir/sid/icd-10", e.MainIcd!.Code, e.MainIcd.Name)),
            ("subject", Ref("Patient", pid)),
            ("encounter", Ref("Encounter", e.Id)),
            ("recordedDate", When(e.ReceivedAt)))));
    }

    // ------------------------------------------------------------ Observation
    private IQueryable<ServiceOrderItem> Approved(int patientId) => _db.OrderItems
        .Include(i => i.ServiceItem).Include(i => i.ServiceOrder)
        .Where(i => i.ServiceOrder!.Encounter!.PatientId == patientId && i.ServiceOrder.Encounter.Status != EncounterStatus.Cancelled
                    && i.Status == OrderItemStatus.Completed && i.ApprovedById != null);

    private static JsonNode Quantity(decimal value, string unit, string? code = null) =>
        code == null ? Node(new { value, unit })! : Node(new { value, unit, system = Ucum, code })!;

    private static JsonObject Obs(string id, string category, JsonNode code, int patientId, int encounterId, DateTime at, params (string, JsonNode?)[] value)
    {
        var fields = new List<(string, JsonNode?)>
        {
            ("status", "final"),
            ("category", Node(new[] { new { coding = new[] { new { system = "http://terminology.hl7.org/CodeSystem/observation-category", code = category } } } })),
            ("code", code), ("subject", Ref("Patient", patientId)), ("encounter", Ref("Encounter", encounterId)), ("effectiveDateTime", When(at))
        };
        fields.AddRange(value);
        return Resource("Observation", id, fields.ToArray());
    }

    private static IEnumerable<JsonObject> VitalObservations(VitalSign v, int patientId)
    {
        JsonObject One(string key, string loinc, string name, decimal value, string unit, string ucum) =>
            Obs($"vital{v.Id}-{key}", "vital-signs", Concept(Loinc, loinc, name), patientId, v.EncounterId, v.MeasuredAt, ("valueQuantity", Quantity(value, unit, ucum)));
        if (v.Pulse is { } hr) yield return One("hr", "8867-4", "Heart rate", hr, "/min", "/min");
        if (v.RespiratoryRate is { } rr) yield return One("rr", "9279-1", "Respiratory rate", rr, "/min", "/min");
        if (v.Temperature is { } t) yield return One("temp", "8310-5", "Body temperature", t, "Cel", "Cel");
        if (v.SpO2 is { } s) yield return One("spo2", "59408-5", "Oxygen saturation by pulse oximetry", s, "%", "%");
        if (v.Weight is { } w) yield return One("weight", "29463-7", "Body weight", w, "kg", "kg");
        if (v.Height is { } h) yield return One("height", "8302-2", "Body height", h, "cm", "cm");
        if (v.Systolic is { } sys && v.Diastolic is { } dia)
        {
            var parts = new[] { ("8480-6", "Systolic blood pressure", sys), ("8462-4", "Diastolic blood pressure", dia) }
                .Select(x => (JsonNode)new JsonObject { ["code"] = Concept(Loinc, x.Item1, x.Item2), ["valueQuantity"] = Quantity(x.Item3, "mmHg", "mm[Hg]") }).ToArray();
            yield return Obs($"vital{v.Id}-bp", "vital-signs", Concept(Loinc, "85354-9", "Blood pressure panel"), patientId, v.EncounterId, v.MeasuredAt, ("component", new JsonArray(parts)));
        }
    }

    private static JsonObject LabObservation(LabResult r, ServiceOrderItem i, int patientId)
    {
        var p = r.LabParameter!;
        var numeric = decimal.TryParse(r.Value.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var n);
        return Obs($"lab{r.Id}", "laboratory", Concept("urn:his:lab-parameter", p.Code, p.Name), patientId, i.ServiceOrder!.EncounterId, i.ResultAt ?? i.ServiceOrder.OrderedAt,
            numeric ? ("valueQuantity", Quantity(n, p.Unit ?? "")) : ("valueString", (JsonNode?)r.Value),
            ("interpretation", r.Flag == null ? null : Node(new[] { new { coding = new[] { new { system = "http://terminology.hl7.org/CodeSystem/v3-ObservationInterpretation", code = r.Flag } } } })),
            ("referenceRange", string.IsNullOrEmpty(p.RefDisplay) ? null : Node(new[] { new { text = p.RefDisplay } })));
    }

    [HttpGet("Observation")]
    public async Task<IActionResult> SearchObservation(string? patient, string? category)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var list = new List<JsonObject>();
        if (category is null or "vital-signs")
        {
            var vitals = await _db.Vitals.Where(v => v.Encounter!.PatientId == pid && v.Encounter.Status != EncounterStatus.Cancelled)
                .OrderByDescending(v => v.MeasuredAt).Take(Limit / 4).ToListAsync();
            list.AddRange(vitals.SelectMany(v => VitalObservations(v, pid)));
        }
        if (category is null or "laboratory")
        {
            var items = await Approved(pid).Include(i => i.Results).ThenInclude(r => r.LabParameter).Where(i => i.Results.Any())
                .OrderByDescending(i => i.ResultAt).Take(Limit / 4).AsSplitQuery().ToListAsync();
            list.AddRange(items.SelectMany(i => i.Results.Select(r => LabObservation(r, i, pid))));
        }
        await LogAsync("Observation", pid);
        return Bundle(list);
    }

    // ------------------------------------------------------------ MedicationRequest
    [HttpGet("MedicationRequest")]
    public async Task<IActionResult> SearchMedicationRequest(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var list = await _db.PrescriptionItems.Include(i => i.Drug).Include(i => i.Prescription)
            .Where(i => i.Prescription!.Encounter!.PatientId == pid).OrderByDescending(i => i.Id).Take(Limit).ToListAsync();
        await LogAsync("MedicationRequest", pid);
        return Bundle(list.Select(i => Resource("MedicationRequest", i.Id.ToString(),
            ("status", i.Prescription!.Status == PrescriptionStatus.Cancelled ? "cancelled" : i.Prescription.Status == PrescriptionStatus.Pending ? "active" : "completed"),
            ("intent", "order"),
            ("medicationCodeableConcept", Concept("urn:his:drug", i.Drug!.Code, i.Drug.Name)),
            ("subject", Ref("Patient", pid)),
            ("encounter", Ref("Encounter", i.Prescription.EncounterId)),
            ("authoredOn", When(i.Prescription.PrescribedAt)),
            ("dosageInstruction", string.IsNullOrEmpty(i.Dosage) ? null : Node(new[] { new { text = i.Dosage } })),
            ("dispenseRequest", Node(new { quantity = new { value = i.Quantity, unit = i.Drug.Unit } })))));
    }

    // ------------------------------------------------------------ Immunization, AllergyIntolerance
    [HttpGet("Immunization")]
    public async Task<IActionResult> SearchImmunization(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var list = await _db.Vaccinations.Where(v => v.PatientId == pid && !v.IsCancelled && v.GivenAt != null).OrderByDescending(v => v.GivenAt).Take(Limit).ToListAsync();
        await LogAsync("Immunization", pid);
        return Bundle(list.Select(v => Resource("Immunization", v.Id.ToString(),
            ("status", "completed"),
            ("vaccineCode", Node(new { text = v.Vaccine })),
            ("patient", Ref("Patient", pid)),
            ("occurrenceDateTime", When(v.GivenAt!.Value)),
            ("lotNumber", v.LotNo),
            ("expirationDate", v.ExpiryDate.Iso()),
            ("site", string.IsNullOrEmpty(v.Site) ? null : Node(new { text = v.Site })),
            ("protocolApplied", Node(new[] { new { doseNumberPositiveInt = v.DoseNo } })),
            ("note", string.IsNullOrEmpty(v.Reaction) ? null : Node(new[] { new { text = v.Reaction } })))));
    }

    /// <summary>Tiền sử dị ứng đang lưu dạng chữ tự do nên chỉ trả một bản ghi dạng văn bản</summary>
    [HttpGet("AllergyIntolerance")]
    public async Task<IActionResult> SearchAllergy(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var p = await _db.Patients.FindAsync(pid);
        await LogAsync("AllergyIntolerance", pid);
        return Bundle(string.IsNullOrWhiteSpace(p?.Allergies) ? Array.Empty<JsonObject>() : new[] { Resource("AllergyIntolerance", $"patient{pid}",
            ("clinicalStatus", Node(new { coding = new[] { new { system = "http://terminology.hl7.org/CodeSystem/allergyintolerance-clinical", code = "active" } } })),
            ("code", Node(new { text = p.Allergies })),
            ("patient", Ref("Patient", pid))) });
    }

    // ------------------------------------------------------------ DiagnosticReport
    [HttpGet("DiagnosticReport")]
    public async Task<IActionResult> SearchDiagnosticReport(string? patient)
    {
        if (PatientId(patient) is not { } pid) return NeedPatient();
        var groups = new[] { ServiceGroup.Lab, ServiceGroup.Imaging, ServiceGroup.Functional };
        var items = await Approved(pid).Include(i => i.Results).Where(i => groups.Contains(i.ServiceItem!.Group))
            .OrderByDescending(i => i.ResultAt).Take(Limit).AsSplitQuery().ToListAsync();
        await LogAsync("DiagnosticReport", pid);
        return Bundle(items.Select(i => Resource("DiagnosticReport", i.Id.ToString(),
            ("status", "final"),
            ("code", Concept("urn:his:service", i.ServiceItem!.Code, i.ServiceItem.Name)),
            ("subject", Ref("Patient", pid)),
            ("encounter", Ref("Encounter", i.ServiceOrder!.EncounterId)),
            ("effectiveDateTime", When(i.ResultAt ?? i.ServiceOrder.OrderedAt)),
            ("result", new JsonArray(i.Results.Select(r => Node(new { reference = $"Observation/lab{r.Id}" })).ToArray())),
            ("conclusion", string.Join("\n", new[] { i.ResultText, i.Conclusion }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } c ? c : null))));
    }
}

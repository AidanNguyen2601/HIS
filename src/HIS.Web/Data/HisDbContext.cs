using Microsoft.EntityFrameworkCore;
using HIS.Web.Models.Entities;

namespace HIS.Web.Data;

public partial class HisDbContext : DbContext
{
    private readonly HIS.Web.Services.CurrentUser? _me;
    public HisDbContext(DbContextOptions<HisDbContext> options, HIS.Web.Services.CurrentUser? me = null) : base(options) => _me = me;

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Bed> Beds => Set<Bed>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<Icd10> Icds => Set<Icd10>();
    public DbSet<ServiceItem> Services => Set<ServiceItem>();
    public DbSet<LabParameter> LabParameters => Set<LabParameter>();
    public DbSet<Drug> Drugs => Set<Drug>();
    public DbSet<DrugInteraction> DrugInteractions => Set<DrugInteraction>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<DrugLot> DrugLots => Set<DrugLot>();
    public DbSet<StockTransaction> StockTransactions => Set<StockTransaction>();
    public DbSet<StockTransactionLine> StockLines => Set<StockTransactionLine>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Encounter> Encounters => Set<Encounter>();
    public DbSet<VitalSign> Vitals => Set<VitalSign>();
    public DbSet<ServiceOrder> ServiceOrders => Set<ServiceOrder>();
    public DbSet<ServiceOrderItem> OrderItems => Set<ServiceOrderItem>();
    public DbSet<LabResult> LabResults => Set<LabResult>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<PrescriptionItem> PrescriptionItems => Set<PrescriptionItem>();
    public DbSet<BedAssignment> BedAssignments => Set<BedAssignment>();
    public DbSet<TreatmentNote> TreatmentNotes => Set<TreatmentNote>();
    public DbSet<DepartmentTransfer> DepartmentTransfers => Set<DepartmentTransfer>();
    public DbSet<Charge> Charges => Set<Charge>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<BhytBatch> BhytBatches => Set<BhytBatch>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<EncounterSignature> EncounterSignatures => Set<EncounterSignature>();
    public DbSet<QueueTicket> QueueTickets => Set<QueueTicket>();
    public DbSet<Vaccination> Vaccinations => Set<Vaccination>();
    public DbSet<BloodUnit> BloodUnits => Set<BloodUnit>();
    public DbSet<Transfusion> Transfusions => Set<Transfusion>();
    public DbSet<AntibioticRequest> AntibioticRequests => Set<AntibioticRequest>();
    public DbSet<Equipment> Equipments => Set<Equipment>();
    public DbSet<EquipmentLog> EquipmentLogs => Set<EquipmentLog>();
    public DbSet<SystemEvent> SystemEvents => Set<SystemEvent>();
    public DbSet<RecordChange> RecordChanges => Set<RecordChange>();
    public DbSet<PatientConsent> PatientConsents => Set<PatientConsent>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<DayOff> DaysOff => Set<DayOff>();
    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();
    public DbSet<PaymentOrder> PaymentOrders => Set<PaymentOrder>();
    public DbSet<QueueCall> QueueCalls => Set<QueueCall>();
    public DbSet<Surgery> Surgeries => Set<Surgery>();
    public DbSet<SurgeryMember> SurgeryMembers => Set<SurgeryMember>();
    public DbSet<TenderContract> TenderContracts => Set<TenderContract>();
    public DbSet<TenderItem> TenderItems => Set<TenderItem>();
    public DbSet<PortalAccount> PortalAccounts => Set<PortalAccount>();
    public DbSet<EmergencyAccess> EmergencyAccesses => Set<EmergencyAccess>();
    public DbSet<PriceSchedule> PriceSchedules => Set<PriceSchedule>();
    public DbSet<ProcedureCode> ProcedureCodes => Set<ProcedureCode>();
    public DbSet<ClinicalForm> ClinicalForms => Set<ClinicalForm>();
    public DbSet<MedicationAdministration> Administrations => Set<MedicationAdministration>();
    public DbSet<CashShift> CashShifts => Set<CashShift>();
    public DbSet<BhytRejection> BhytRejections => Set<BhytRejection>();
    public DbSet<DrugRequisition> Requisitions => Set<DrugRequisition>();
    public DbSet<MedicalArchive> Archives => Set<MedicalArchive>();
    public DbSet<ArchiveLoan> ArchiveLoans => Set<ArchiveLoan>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Tiền / số lượng: numeric(18,2). Ngày giờ: timestamp without time zone (giờ địa phương Việt Nam)
        b.Properties<decimal>().HavePrecision(18, 2);
        b.Properties<DateTime>().HaveColumnType("timestamp without time zone");
        b.Properties<DateTime?>().HaveColumnType("timestamp without time zone");
    }

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb);
        // Lọc cột không phân biệt dấu (Infrastructure/ServerGrid.cs); extension thuộc loại "trusted" nên tài khoản sở hữu CSDL tự tạo được
        mb.HasPostgresExtension("unaccent");
        mb.Entity<UserPreference>().HasIndex(p => new { p.UserId, p.Key }).IsUnique();

        mb.Entity<Department>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Room>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<PortalAccount>().HasIndex(x => x.PatientId).IsUnique();
        mb.Entity<Bed>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<QueueTicket>().HasIndex(x => new { x.Date, x.Number }).IsUnique();
        mb.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        mb.Entity<Vaccination>().HasIndex(x => x.PatientId);
        mb.Entity<Vaccination>().HasIndex(x => x.NextDueDate);
        mb.Entity<Vaccination>().HasOne(v => v.ScreenedBy).WithMany().HasForeignKey(v => v.ScreenedById);
        mb.Entity<Vaccination>().HasOne(v => v.GivenBy).WithMany().HasForeignKey(v => v.GivenById);
        mb.Entity<BloodUnit>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Transfusion>().HasIndex(x => x.EncounterId);
        mb.Entity<Transfusion>().HasIndex(x => x.BloodUnitId).IsUnique();
        mb.Entity<Transfusion>().HasOne(t => t.IssuedBy).WithMany().HasForeignKey(t => t.IssuedById);
        mb.Entity<Transfusion>().HasOne(t => t.Nurse).WithMany().HasForeignKey(t => t.NurseId);
        mb.Entity<Transfusion>().HasOne(t => t.Checker).WithMany().HasForeignKey(t => t.CheckerId);
        mb.Entity<AntibioticRequest>().HasIndex(x => new { x.PrescriptionId, x.DrugId }).IsUnique();
        mb.Entity<AntibioticRequest>().HasOne(r => r.ReviewedBy).WithMany().HasForeignKey(r => r.ReviewedById);
        mb.Entity<Equipment>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Icd10>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<ServiceItem>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Drug>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Supplier>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Warehouse>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Patient>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<Patient>().HasIndex(x => x.IdentityNo);
        mb.Entity<Patient>().HasIndex(x => x.InsuranceCardNo);
        mb.Entity<Patient>().HasIndex(x => x.Phone);
        mb.Entity<Encounter>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<Encounter>().HasIndex(x => new { x.Status, x.Type });
        mb.Entity<Encounter>().HasIndex(x => x.ReceivedAt);
        // Trang chủ, báo cáo và sổ quỹ lọc theo các mốc ngày này
        mb.Entity<Encounter>().HasIndex(x => x.SettledAt);
        mb.Entity<Encounter>().HasIndex(x => x.EndedAt);
        mb.Entity<Payment>().HasIndex(x => x.PaidAt);
        mb.Entity<ServiceOrderItem>().HasIndex(x => x.ResultAt);
        mb.Entity<ServiceOrder>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<Prescription>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<StockTransaction>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<Payment>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<BhytBatch>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<DrugLot>().HasIndex(x => new { x.WarehouseId, x.DrugId, x.LotNo, x.ExpiryDate }).IsUnique();
        mb.Entity<AuditLog>().HasIndex(x => x.At);
        mb.Entity<AuditLog>().HasIndex(x => x.PatientId);
        // Mỗi hồ sơ chỉ có một chữ ký còn hiệu lực
        mb.Entity<EncounterSignature>().HasIndex(x => x.EncounterId).IsUnique().HasFilter("\"RevokedAt\" IS NULL");
        mb.Entity<EncounterSignature>().HasOne(s => s.SignedBy).WithMany().HasForeignKey(s => s.SignedById);
        mb.Entity<EncounterSignature>().HasOne(s => s.RevokedBy).WithMany().HasForeignKey(s => s.RevokedById);
        mb.Entity<RecordChange>().HasIndex(x => x.EncounterId);
        mb.Entity<RecordChange>().HasIndex(x => x.PatientId);
        mb.Entity<PatientConsent>().HasIndex(x => x.PatientId);
        mb.Entity<Appointment>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<Appointment>().HasIndex(x => x.ScheduledAt);
        mb.Entity<DoctorSchedule>().HasIndex(x => new { x.DoctorId, x.Weekday });
        mb.Entity<DayOff>().HasIndex(x => x.ToDate);
        mb.Entity<DoctorProfile>().Property(x => x.Id).ValueGeneratedNever();
        mb.Entity<DoctorProfile>().HasOne<AppUser>().WithOne().HasForeignKey<DoctorProfile>(x => x.Id);
        mb.Entity<PaymentOrder>().HasIndex(x => x.TxnRef).IsUnique();
        mb.Entity<Appointment>().HasIndex(x => x.PayToken).IsUnique();
        mb.Entity<QueueCall>().HasIndex(x => x.CalledAt);
        mb.Entity<Surgery>().HasIndex(x => x.ScheduledAt);
        mb.Entity<TenderContract>().HasIndex(x => x.Number).IsUnique();

        mb.Entity<Charge>().HasOne(c => c.Prepayment).WithMany().HasForeignKey(c => c.PrepaymentId);
        mb.Entity<StockTransaction>().HasOne(t => t.Warehouse).WithMany().HasForeignKey(t => t.WarehouseId);
        mb.Entity<StockTransaction>().HasOne(t => t.CounterWarehouse).WithMany().HasForeignKey(t => t.CounterWarehouseId);
        mb.Entity<DepartmentTransfer>().HasOne(t => t.FromDepartment).WithMany().HasForeignKey(t => t.FromDepartmentId);
        mb.Entity<DepartmentTransfer>().HasOne(t => t.ToDepartment).WithMany().HasForeignKey(t => t.ToDepartmentId);
        mb.Entity<ServiceOrderItem>().HasOne(i => i.PerformedBy).WithMany().HasForeignKey(i => i.PerformedById);
        mb.Entity<ServiceOrderItem>().HasOne(i => i.ApprovedBy).WithMany().HasForeignKey(i => i.ApprovedById);
        mb.Entity<Encounter>().HasOne(e => e.Doctor).WithMany().HasForeignKey(e => e.DoctorId);
        mb.Entity<Encounter>().HasOne(e => e.ReceivedBy).WithMany().HasForeignKey(e => e.ReceivedById);
        mb.Entity<Encounter>().HasOne(e => e.SettledBy).WithMany().HasForeignKey(e => e.SettledById);
        mb.Entity<Prescription>().HasOne(p => p.Doctor).WithMany().HasForeignKey(p => p.DoctorId);
        mb.Entity<Prescription>().HasOne(p => p.DispensedBy).WithMany().HasForeignKey(p => p.DispensedById);

        mb.Entity<EmergencyAccess>().HasIndex(x => new { x.UserId, x.EncounterId });
        mb.Entity<ProcedureCode>().HasIndex(x => x.Code).IsUnique();
        mb.Entity<ClinicalForm>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<ClinicalForm>().HasIndex(x => x.EncounterId);
        mb.Entity<ClinicalForm>().Property(x => x.DataJson).HasColumnType("text");
        mb.Entity<MedicationAdministration>().HasIndex(x => x.EncounterId);
        mb.Entity<CashShift>().HasIndex(x => x.Number).IsUnique();
        // Mỗi thu ngân chỉ có một ca đang mở
        mb.Entity<CashShift>().HasIndex(x => x.CashierId).IsUnique().HasFilter("\"ClosedAt\" IS NULL");
        mb.Entity<DrugRequisition>().HasIndex(x => x.Number).IsUnique();
        mb.Entity<DrugRequisition>().HasOne(r => r.CreatedBy).WithMany().HasForeignKey(r => r.CreatedById);
        mb.Entity<DrugRequisition>().HasOne(r => r.HandledBy).WithMany().HasForeignKey(r => r.HandledById);
        mb.Entity<MedicalArchive>().HasIndex(x => x.EncounterId).IsUnique();
        mb.Entity<MedicalArchive>().HasIndex(x => x.ArchiveNo).IsUnique();
        mb.Entity<Patient>().HasOne<Patient>().WithMany().HasForeignKey(p => p.MergedIntoId);

        // Hai người cùng sửa một dòng: lần lưu sau bị từ chối (cột hệ thống xmin của PostgreSQL), không ghi đè âm thầm
        foreach (var type in new[] { typeof(Encounter), typeof(DrugLot), typeof(Prescription), typeof(Charge), typeof(Payment), typeof(ServiceOrderItem), typeof(Appointment), typeof(Surgery), typeof(DrugRequisition), typeof(ClinicalForm), typeof(Vaccination), typeof(BloodUnit), typeof(Transfusion) })
            mb.Entity(type).Property<uint>("Version").IsRowVersion();

        // Hồ sơ y tế không xóa cứng: mọi khóa ngoại RESTRICT
        foreach (var fk in mb.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}

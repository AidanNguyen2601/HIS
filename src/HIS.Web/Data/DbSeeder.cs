using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using HIS.Web.Models.Entities;

namespace HIS.Web.Data;

/// <summary>
/// Tạo CSDL và dữ liệu mẫu: khoa phòng, giường, người dùng, ICD-10 thường gặp, dịch vụ kỹ thuật, thuốc, tồn kho đầu kỳ.
/// Giá dịch vụ / thuốc là số liệu minh họa – bệnh viện cập nhật theo giá được phê duyệt.
/// </summary>
public static class DbSeeder
{
    public const string DemoPassword = "Abc@123";

    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        var retries = config.GetValue("Database:StartupRetries", 20);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<HisDbContext>();
                await MigrateAsync(db, logger);
                if (config.GetValue("Database:SeedOnStartup", true)) await SeedAsync(db);
                logger.LogInformation("Cơ sở dữ liệu HIS sẵn sàng.");
                return;
            }
            catch (Exception ex) when (attempt < retries && ex is Npgsql.NpgsqlException or System.Net.Sockets.SocketException or TimeoutException or InvalidOperationException)
            {
                logger.LogWarning("Chưa kết nối được PostgreSQL (lần {Attempt}/{Retries}): {Message}", attempt, retries, ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }

    /// <summary>
    /// Áp dụng migrations. CSDL do bản cũ tạo bằng EnsureCreated đã có bảng nhưng chưa có lịch sử migration:
    /// đánh dấu migration đầu tiên là đã áp dụng để chỉ chạy phần thay đổi về sau, giữ nguyên dữ liệu.
    /// </summary>
    private static async Task MigrateAsync(HisDbContext db, ILogger logger)
    {
        var creator = db.GetService<IRelationalDatabaseCreator>();
        var history = db.GetService<IHistoryRepository>();
        if (await creator.ExistsAsync() && await creator.HasTablesAsync() && !await history.ExistsAsync())
        {
            var baseline = db.Database.GetMigrations().First();
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync(history.GetCreateScript());
            await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(baseline, ProductInfo.GetVersion())));
            await tx.CommitAsync();
            logger.LogInformation("CSDL có sẵn: đã đánh dấu migration gốc {Migration}.", baseline);
        }
        await db.Database.MigrateAsync();
    }

    private static async Task SeedAsync(HisDbContext db)
    {
        if (await db.Users.AnyAsync()) return;
        var now = DateTime.Now;

        // ---------------- Khoa / phòng
        var dKkb = new Department { Code = "K01", Name = "Khoa Khám bệnh", Type = DepartmentType.Outpatient };
        var dCc = new Department { Code = "K02", Name = "Khoa Cấp cứu", Type = DepartmentType.Emergency, HasBeds = true };
        var dNoi = new Department { Code = "K03", Name = "Khoa Nội tổng hợp", Type = DepartmentType.Clinical, HasBeds = true };
        var dNgoai = new Department { Code = "K19", Name = "Khoa Ngoại tổng hợp", Type = DepartmentType.Clinical, HasBeds = true };
        var dNhi = new Department { Code = "K26", Name = "Khoa Nhi", Type = DepartmentType.Clinical, HasBeds = true };
        var dXn = new Department { Code = "K46", Name = "Khoa Xét nghiệm", Type = DepartmentType.Paraclinical };
        var dCdha = new Department { Code = "K48", Name = "Khoa Chẩn đoán hình ảnh", Type = DepartmentType.Paraclinical };
        var dDuoc = new Department { Code = "K50", Name = "Khoa Dược", Type = DepartmentType.Pharmacy };
        var dKhth = new Department { Code = "P01", Name = "Phòng Kế hoạch tổng hợp", Type = DepartmentType.Administrative };
        var dTckt = new Department { Code = "P05", Name = "Phòng Tài chính kế toán", Type = DepartmentType.Administrative };
        db.Departments.AddRange(dKkb, dCc, dNoi, dNgoai, dNhi, dXn, dCdha, dDuoc, dKhth, dTckt);

        var rooms = new List<Room>
        {
            new() { Code = "PK01", Name = "Phòng khám Nội 1", Department = dKkb, Type = RoomType.Clinic },
            new() { Code = "PK02", Name = "Phòng khám Nội 2", Department = dKkb, Type = RoomType.Clinic },
            new() { Code = "PK03", Name = "Phòng khám Ngoại", Department = dKkb, Type = RoomType.Clinic },
            new() { Code = "PK04", Name = "Phòng khám Nhi", Department = dKkb, Type = RoomType.Clinic },
            new() { Code = "PKCC", Name = "Phòng khám Cấp cứu", Department = dCc, Type = RoomType.Clinic },
            new() { Code = "XN01", Name = "Phòng Xét nghiệm sinh hóa – huyết học", Department = dXn, Type = RoomType.Lab },
            new() { Code = "CD01", Name = "Phòng X-quang", Department = dCdha, Type = RoomType.Imaging },
            new() { Code = "CD02", Name = "Phòng Siêu âm – Điện tim", Department = dCdha, Type = RoomType.Imaging },
            new() { Code = "PM01", Name = "Phòng mổ 1", Department = dNgoai, Type = RoomType.Operating },
            new() { Code = "PTT01", Name = "Phòng thủ thuật Cấp cứu", Department = dCc, Type = RoomType.Operating },
        };
        var wards = new List<Room>
        {
            new() { Code = "B-CC1", Name = "Buồng Cấp cứu 1", Department = dCc, Type = RoomType.Ward },
            new() { Code = "B-NOI1", Name = "Buồng Nội 101", Department = dNoi, Type = RoomType.Ward },
            new() { Code = "B-NOI2", Name = "Buồng Nội 102", Department = dNoi, Type = RoomType.Ward },
            new() { Code = "B-NGO1", Name = "Buồng Ngoại 201", Department = dNgoai, Type = RoomType.Ward },
            new() { Code = "B-NHI1", Name = "Buồng Nhi 301", Department = dNhi, Type = RoomType.Ward },
        };
        db.Rooms.AddRange(rooms); db.Rooms.AddRange(wards);

        // ---------------- Người dùng
        var hasher = new PasswordHasher<AppUser>();
        AppUser U(string u, string name, string role, string? title, string? code, Department? dept)
        {
            var x = new AppUser { Username = u, FullName = name, Role = role, Title = title, PractitionerCode = code, Department = dept, CreatedAt = now };
            x.PasswordHash = hasher.HashPassword(x, DemoPassword);
            return x;
        }
        db.Users.AddRange(
            U("admin", "Quản trị hệ thống", AppRoles.Admin, null, null, dKhth),
            U("giamdoc", "Nguyễn Văn Phúc", AppRoles.Director, "TS.BS", "000101/HCM-CCHN", dKhth),
            U("tiepdon", "Trần Thị Mai", AppRoles.Receptionist, null, null, dKkb),
            U("bsnoi", "Lê Minh Tuấn", AppRoles.Doctor, "BS.CKI", "001234/HCM-CCHN", dKkb),
            U("bsnoitru", "Phạm Thu Hà", AppRoles.Doctor, "ThS.BS", "002345/HCM-CCHN", dNoi),
            U("bsngoai", "Võ Quốc Bảo", AppRoles.Doctor, "BS.CKII", "003456/HCM-CCHN", dNgoai),
            U("dieuduong", "Đặng Thị Hồng", AppRoles.Nurse, "CNĐD", "004567/HCM-CCHN", dNoi),
            U("xetnghiem", "Huỳnh Văn Lộc", AppRoles.LabTech, "KTV", "005678/HCM-CCHN", dXn),
            U("cdha", "Bùi Thanh Sơn", AppRoles.ImagingTech, "BS.CKI", "006789/HCM-CCHN", dCdha),
            U("duoc", "Ngô Thị Lan", AppRoles.Pharmacist, "DS.CKI", "007890/HCM-CCHD", dDuoc),
            U("thungan", "Lý Thị Kim", AppRoles.Cashier, null, null, dTckt),
            U("giamdinh", "Châu Văn Nam", AppRoles.Insurance, null, null, dKhth));

        // ---------------- ICD-10 thường gặp
        var icds = new (string Code, string Name, string Chapter)[]
        {
            ("A09", "Tiêu chảy và viêm dạ dày – ruột có nguồn gốc nhiễm trùng", "I"), ("A90", "Sốt Dengue [sốt dengue cổ điển]", "I"),
            ("A91", "Sốt xuất huyết Dengue", "I"), ("B34.9", "Nhiễm virus, không đặc hiệu", "I"),
            ("E11", "Bệnh đái tháo đường type 2", "IV"), ("E11.9", "Đái tháo đường type 2 không có biến chứng", "IV"),
            ("E78.5", "Tăng lipid máu, không đặc hiệu", "IV"), ("E87.6", "Hạ kali máu", "IV"),
            ("I10", "Bệnh lý tăng huyết áp vô căn (nguyên phát)", "IX"), ("I11.9", "Bệnh tim do tăng huyết áp không suy tim", "IX"),
            ("I20.9", "Cơn đau thắt ngực, không đặc hiệu", "IX"), ("I25.1", "Bệnh tim xơ vữa", "IX"), ("I50.9", "Suy tim, không đặc hiệu", "IX"),
            ("I63.9", "Nhồi máu não, không đặc hiệu", "IX"), ("J00", "Viêm mũi họng cấp [cảm thường]", "X"), ("J02.9", "Viêm họng cấp, không đặc hiệu", "X"),
            ("J03.9", "Viêm amidan cấp, không đặc hiệu", "X"), ("J06.9", "Nhiễm trùng hô hấp trên cấp, không đặc hiệu", "X"),
            ("J18.9", "Viêm phổi, không đặc hiệu", "X"), ("J20.9", "Viêm phế quản cấp, không đặc hiệu", "X"), ("J44.9", "Bệnh phổi tắc nghẽn mạn tính, không đặc hiệu", "X"),
            ("J45.9", "Hen phế quản, không đặc hiệu", "X"), ("K21.9", "Bệnh trào ngược dạ dày – thực quản không viêm thực quản", "XI"),
            ("K25.9", "Loét dạ dày không đặc hiệu", "XI"), ("K29.7", "Viêm dạ dày, không đặc hiệu", "XI"), ("K35.8", "Viêm ruột thừa cấp khác và không đặc hiệu", "XI"),
            ("K59.0", "Táo bón", "XI"), ("K76.0", "Gan nhiễm mỡ không phân loại nơi khác", "XI"), ("K80.2", "Sỏi túi mật không viêm túi mật", "XI"),
            ("M54.5", "Đau thắt lưng", "XIII"), ("M17.9", "Thoái hóa khớp gối, không đặc hiệu", "XIII"), ("M10.9", "Bệnh gút, không đặc hiệu", "XIII"),
            ("N18.9", "Bệnh thận mạn, không đặc hiệu", "XIV"), ("N20.0", "Sỏi thận", "XIV"), ("N39.0", "Nhiễm trùng đường tiết niệu, vị trí không xác định", "XIV"),
            ("R05", "Ho", "XVIII"), ("R10.4", "Đau bụng khác và không xác định", "XVIII"), ("R50.9", "Sốt, không đặc hiệu", "XVIII"), ("R51", "Đau đầu", "XVIII"),
            ("S52.5", "Gãy đầu dưới xương quay", "XIX"), ("S61.9", "Vết thương cổ tay và bàn tay, phần không xác định", "XIX"), ("T78.4", "Dị ứng, không đặc hiệu", "XIX"),
            ("Z00.0", "Khám sức khỏe tổng quát", "XXI"),
        };
        db.Icds.AddRange(icds.Select(i => new Icd10 { Code = i.Code, Name = i.Name, Chapter = "Chương " + i.Chapter }));

        // ---------------- Dịch vụ kỹ thuật
        ServiceItem S(string code, string name, ServiceGroup g, decimal bhyt, decimal fee, Department? dept, string unit = "Lần") =>
            new() { Code = code, Name = name, Group = g, BhytPrice = bhyt, FeePrice = fee, Department = dept, Unit = unit };
        var exNoi = S("02.1896", "Khám Nội", ServiceGroup.Exam, 42_100, 60_000, dKkb);
        var exNgoai = S("10.1900", "Khám Ngoại", ServiceGroup.Exam, 42_100, 60_000, dKkb);
        var exNhi = S("03.1899", "Khám Nhi", ServiceGroup.Exam, 42_100, 60_000, dKkb);
        var exCc = S("01.1895", "Khám Cấp cứu", ServiceGroup.Exam, 42_100, 80_000, dCc);
        var exDv = S("KDV.01", "Khám theo yêu cầu (chuyên gia)", ServiceGroup.Exam, 0, 200_000, dKkb); exDv.IsBhyt = false;
        var cbc = S("22.0120.1370", "Tổng phân tích tế bào máu ngoại vi (bằng máy đếm laser)", ServiceGroup.Lab, 46_200, 70_000, dXn);
        var glu = S("23.0075.1494", "Định lượng Glucose [Máu]", ServiceGroup.Lab, 21_500, 35_000, dXn);
        var hba1c = S("23.0083.1523", "Định lượng HbA1c [Máu]", ServiceGroup.Lab, 101_000, 150_000, dXn);
        var lipid = S("23.0041.1506", "Bộ mỡ máu (Cholesterol, Triglycerid, HDL-C, LDL-C)", ServiceGroup.Lab, 107_600, 160_000, dXn);
        var gan = S("23.0019.1493", "Chức năng gan (AST, ALT)", ServiceGroup.Lab, 43_000, 70_000, dXn);
        var than = S("23.0051.1494", "Chức năng thận (Ure, Creatinin)", ServiceGroup.Lab, 43_000, 70_000, dXn);
        var nt = S("23.0206.1596", "Tổng phân tích nước tiểu (bằng máy tự động)", ServiceGroup.Lab, 27_400, 45_000, dXn);
        var crp = S("23.0039.1472", "Định lượng CRP", ServiceGroup.Lab, 53_800, 80_000, dXn);
        var ns1 = S("24.0164.1622", "Dengue virus NS1Ag test nhanh", ServiceGroup.Lab, 129_000, 180_000, dXn);
        var xqNguc = S("18.0119.0028", "Chụp X-quang ngực thẳng (kỹ thuật số)", ServiceGroup.Imaging, 65_400, 120_000, dCdha);
        var xqCs = S("18.0074.0028", "Chụp X-quang cột sống thắt lưng thẳng nghiêng", ServiceGroup.Imaging, 97_200, 160_000, dCdha);
        var saBung = S("18.0001.0001", "Siêu âm ổ bụng (gan mật, tụy, lách, thận, bàng quang)", ServiceGroup.Imaging, 43_900, 120_000, dCdha);
        var saTim = S("18.0019.0004", "Siêu âm Doppler tim, van tim", ServiceGroup.Imaging, 233_000, 350_000, dCdha);
        var ecg = S("02.0085.1778", "Điện tim thường", ServiceGroup.Functional, 32_800, 60_000, dCdha);
        var khauVt = S("10.9001.0075", "Khâu vết thương phần mềm tổn thương nông chiều dài < 10 cm", ServiceGroup.Procedure, 178_000, 250_000, dCc);
        var thayBang = S("10.9002.0200", "Thay băng vết thương chiều dài < 15 cm", ServiceGroup.Procedure, 57_600, 80_000, dCc);
        var truyen = S("01.0001.0215", "Truyền tĩnh mạch", ServiceGroup.Procedure, 21_400, 40_000, dCc);
        var vcCc = S("VC.001", "Vận chuyển người bệnh bằng xe cứu thương (nội thành)", ServiceGroup.Transport, 0, 500_000, dCc); vcCc.IsBhyt = false;
        var gNoi = S("K03.1910", "Ngày giường bệnh Nội khoa loại 1 (BV hạng II)", ServiceGroup.BedDay, 199_100, 250_000, dNoi, "Ngày");
        var gNgoai = S("K19.1920", "Ngày giường bệnh Ngoại khoa loại 2 (BV hạng II)", ServiceGroup.BedDay, 225_600, 280_000, dNgoai, "Ngày");
        var gNhi = S("K26.1910", "Ngày giường bệnh Nhi khoa loại 1 (BV hạng II)", ServiceGroup.BedDay, 199_100, 250_000, dNhi, "Ngày");
        var gHscc = S("K02.1901", "Ngày giường Hồi sức cấp cứu (BV hạng II)", ServiceGroup.BedDay, 386_500, 450_000, dCc, "Ngày");
        db.Services.AddRange(exNoi, exNgoai, exNhi, exCc, exDv, cbc, glu, hba1c, lipid, gan, than, nt, crp, ns1, xqNguc, xqCs, saBung, saTim, ecg,
            khauVt, thayBang, truyen, vcCc, gNoi, gNgoai, gNhi, gHscc);

        void P(ServiceItem s, string code, string name, string? unit, decimal? lo, decimal? hi, string? text = null) =>
            s.Parameters.Add(new LabParameter { Code = code, Name = name, Unit = unit, RefLow = lo, RefHigh = hi, RefText = text, SortOrder = s.Parameters.Count + 1 });
        P(cbc, "WBC", "Số lượng bạch cầu (WBC)", "G/L", 4, 10); P(cbc, "RBC", "Số lượng hồng cầu (RBC)", "T/L", 3.8m, 5.8m);
        P(cbc, "HGB", "Huyết sắc tố (HGB)", "g/L", 120, 170); P(cbc, "HCT", "Hematocrit (HCT)", "%", 36, 50);
        P(cbc, "PLT", "Số lượng tiểu cầu (PLT)", "G/L", 150, 400); P(cbc, "NEU", "Tỷ lệ bạch cầu trung tính (NEU%)", "%", 40, 75);
        P(glu, "GLU", "Glucose", "mmol/L", 3.9m, 6.4m);
        P(hba1c, "HBA1C", "HbA1c", "%", 4, 6.4m);
        P(lipid, "CHOL", "Cholesterol toàn phần", "mmol/L", null, 5.2m); P(lipid, "TG", "Triglycerid", "mmol/L", null, 1.7m);
        P(lipid, "HDL", "HDL-C", "mmol/L", 0.9m, null); P(lipid, "LDL", "LDL-C", "mmol/L", null, 3.4m);
        P(gan, "AST", "AST (GOT)", "U/L", null, 40); P(gan, "ALT", "ALT (GPT)", "U/L", null, 40);
        P(than, "URE", "Ure", "mmol/L", 2.5m, 7.5m); P(than, "CRE", "Creatinin", "µmol/L", 62, 120);
        P(nt, "PRO", "Protein niệu", null, null, null, "Âm tính"); P(nt, "GLU-U", "Glucose niệu", null, null, null, "Âm tính");
        P(nt, "LEU", "Bạch cầu niệu", null, null, null, "Âm tính"); P(nt, "NIT", "Nitrit", null, null, null, "Âm tính");
        P(crp, "CRP", "CRP", "mg/L", null, 5);
        P(ns1, "NS1", "Dengue NS1Ag", null, null, null, "Âm tính");

        // ---------------- Giường bệnh
        var beds = new List<Bed>();
        void B(Room r, ServiceItem s, int count) { for (var i = 1; i <= count; i++) beds.Add(new Bed { Code = $"{r.Code}-{i:00}", Room = r, ServiceItem = s }); }
        B(wards[0], gHscc, 4); B(wards[1], gNoi, 6); B(wards[2], gNoi, 6); B(wards[3], gNgoai, 6); B(wards[4], gNhi, 6);
        db.Beds.AddRange(beds);

        // ---------------- Thuốc
        Drug Dr(string code, string name, string ing, string strength, string unit, string route, decimal price, string reg, string mfr, decimal min = 100) =>
            new() { Code = code, Name = name, ActiveIngredient = ing, Strength = strength, Unit = unit, Route = route, Price = price, RegistrationNo = reg, Manufacturer = mfr, MinStock = min };
        var drugs = new List<Drug>
        {
            Dr("40.1", "Paracetamol 500mg", "Paracetamol", "500mg", "Viên", "Uống", 350, "VD-22180-15", "Công ty CP Dược Hậu Giang – Việt Nam", 500),
            Dr("40.2", "Efferalgan 500mg", "Paracetamol", "500mg", "Viên sủi", "Uống", 3_100, "VN-20934-18", "UPSA – Pháp"),
            Dr("40.48", "Amoxicillin 500mg", "Amoxicillin", "500mg", "Viên", "Uống", 900, "VD-25321-16", "Công ty CP Dược phẩm Imexpharm – Việt Nam", 300),
            Dr("40.51", "Augmentin 625mg", "Amoxicillin + Acid clavulanic", "500mg + 125mg", "Viên", "Uống", 13_800, "VN-16488-13", "GlaxoSmithKline – Anh"),
            Dr("40.86", "Cefuroxim 500mg", "Cefuroxim", "500mg", "Viên", "Uống", 4_500, "VD-24811-16", "Công ty CP Pymepharco – Việt Nam"),
            Dr("40.88", "Ceftriaxon 1g", "Ceftriaxon", "1g", "Lọ", "Tiêm tĩnh mạch", 18_500, "VD-26880-17", "Công ty CP Dược phẩm VCP – Việt Nam", 50),
            Dr("40.150", "Azithromycin 500mg", "Azithromycin", "500mg", "Viên", "Uống", 6_200, "VD-27443-17", "Công ty CP Dược phẩm Imexpharm – Việt Nam"),
            Dr("40.312", "Amlodipin 5mg", "Amlodipin", "5mg", "Viên", "Uống", 250, "VD-23655-15", "Công ty CP Dược phẩm Stada – Việt Nam", 500),
            Dr("40.318", "Losartan 50mg", "Losartan", "50mg", "Viên", "Uống", 1_200, "VD-28921-18", "Công ty CP Dược phẩm Stada – Việt Nam", 300),
            Dr("40.330", "Bisoprolol 2,5mg", "Bisoprolol", "2,5mg", "Viên", "Uống", 1_050, "VD-30112-18", "Công ty CP Pymepharco – Việt Nam"),
            Dr("40.400", "Metformin 850mg", "Metformin", "850mg", "Viên", "Uống", 600, "VD-25014-16", "Công ty CP Dược Hậu Giang – Việt Nam", 500),
            Dr("40.405", "Gliclazid 30mg MR", "Gliclazid", "30mg", "Viên", "Uống", 1_400, "VD-26119-17", "Công ty CP Dược phẩm Savi – Việt Nam"),
            Dr("40.420", "Atorvastatin 20mg", "Atorvastatin", "20mg", "Viên", "Uống", 1_500, "VD-28214-17", "Công ty CP Dược phẩm Stada – Việt Nam", 300),
            Dr("40.677", "Omeprazol 20mg", "Omeprazol", "20mg", "Viên", "Uống", 700, "VD-21650-14", "Công ty CP Dược phẩm Domesco – Việt Nam", 300),
            Dr("40.690", "Esomeprazol 40mg", "Esomeprazol", "40mg", "Lọ", "Tiêm tĩnh mạch", 45_000, "VN-21456-18", "AstraZeneca – Thụy Điển", 30),
            Dr("40.60", "Ibuprofen 400mg", "Ibuprofen", "400mg", "Viên", "Uống", 800, "VD-24120-16", "Công ty CP Dược phẩm Mekophar – Việt Nam"),
            Dr("40.65", "Aspirin 81mg", "Acid acetylsalicylic", "81mg", "Viên", "Uống", 400, "VD-25100-16", "Công ty CP Traphaco – Việt Nam", 300),
            Dr("40.66", "Clopidogrel 75mg", "Clopidogrel", "75mg", "Viên", "Uống", 2_300, "VD-27741-17", "Công ty CP Dược phẩm Stada – Việt Nam"),
            Dr("40.900", "Natri clorid 0,9% 500ml", "Natri clorid", "0,9%", "Chai", "Tiêm truyền", 10_500, "VD-23002-15", "Công ty CP Fresenius Kabi Bidiphar – Việt Nam", 100),
            Dr("40.905", "Ringer lactat 500ml", "Natri clorid + Kali clorid + Calci clorid + Natri lactat", "500ml", "Chai", "Tiêm truyền", 11_800, "VD-24515-16", "Công ty CP Fresenius Kabi Bidiphar – Việt Nam", 100),
            Dr("40.950", "Oresol 245", "Natri clorid + Kali clorid + Natri citrat + Glucose", "4,1g", "Gói", "Uống", 1_200, "VD-20011-13", "Công ty CP Dược Hậu Giang – Việt Nam"),
            Dr("40.700", "Domperidon 10mg", "Domperidon", "10mg", "Viên", "Uống", 300, "VD-21412-14", "Công ty CP Dược phẩm TV.Pharm – Việt Nam"),
            Dr("40.810", "Salbutamol 2mg", "Salbutamol", "2mg", "Viên", "Uống", 200, "VD-22911-15", "Công ty CP Dược phẩm Khánh Hòa – Việt Nam"),
            Dr("40.20", "Loratadin 10mg", "Loratadin", "10mg", "Viên", "Uống", 350, "VD-26777-17", "Công ty CP Dược phẩm Agimexpharm – Việt Nam"),
            Dr("40.180", "Warfarin 2mg", "Warfarin", "2mg", "Viên", "Uống", 2_000, "VN-19877-16", "Teva – Ba Lan", 50),
            Dr("TPCN.01", "Vitamin tổng hợp (ngoài danh mục BHYT)", "Vitamin tổng hợp", "", "Viên", "Uống", 3_500, "", "Việt Nam", 0),
        };
        drugs[^1].IsBhyt = false;
        // Vật tư y tế dùng chung kho theo lô với thuốc (giá, số đăng ký chỉ là dữ liệu mẫu)
        foreach (var (code, name, kind, unit, price) in new[] { ("VT.001", "Bơm tiêm 5ml", "Bơm kim tiêm", "Cái", 900m), ("VT.002", "Găng tay phẫu thuật vô khuẩn", "Găng tay", "Đôi", 4_500m),
                     ("VT.003", "Chỉ khâu tiêu 3/0", "Chỉ khâu", "Sợi", 38_000m), ("VT.004", "Gạc vô khuẩn 10x10cm", "Bông băng gạc", "Miếng", 1_100m) })
        {
            var vt = Dr(code, name, kind, "", unit, "", price, "", "Việt Nam", 100);
            vt.IsSupply = true;
            drugs.Add(vt);
        }
        drugs.First(d => d.Code == "40.51").BhytRatePct = 100;
        db.Drugs.AddRange(drugs);

        db.DrugInteractions.AddRange(
            new DrugInteraction { IngredientA = "Warfarin", IngredientB = "Acid acetylsalicylic", Severity = InteractionSeverity.Major, Description = "Tăng nguy cơ chảy máu nghiêm trọng." },
            new DrugInteraction { IngredientA = "Warfarin", IngredientB = "Ibuprofen", Severity = InteractionSeverity.Major, Description = "NSAID làm tăng nguy cơ xuất huyết tiêu hóa khi dùng cùng thuốc kháng vitamin K." },
            new DrugInteraction { IngredientA = "Clopidogrel", IngredientB = "Omeprazol", Severity = InteractionSeverity.Moderate, Description = "Omeprazol làm giảm hoạt tính chống kết tập tiểu cầu của clopidogrel – cân nhắc thay bằng pantoprazol." },
            new DrugInteraction { IngredientA = "Clopidogrel", IngredientB = "Esomeprazol", Severity = InteractionSeverity.Moderate, Description = "Esomeprazol làm giảm hiệu quả của clopidogrel." },
            new DrugInteraction { IngredientA = "Acid acetylsalicylic", IngredientB = "Ibuprofen", Severity = InteractionSeverity.Moderate, Description = "Ibuprofen làm giảm tác dụng bảo vệ tim mạch của aspirin liều thấp, tăng nguy cơ loét." },
            new DrugInteraction { IngredientA = "Losartan", IngredientB = "Ibuprofen", Severity = InteractionSeverity.Moderate, Description = "NSAID làm giảm tác dụng hạ áp và tăng nguy cơ suy thận." },
            new DrugInteraction { IngredientA = "Azithromycin", IngredientB = "Domperidon", Severity = InteractionSeverity.Major, Description = "Tăng nguy cơ kéo dài khoảng QT, loạn nhịp." });

        // ---------------- Kho & nhà cung cấp
        var whMain = new Warehouse { Code = "KHO-C", Name = "Kho chính", Type = WarehouseType.Main };
        var whOut = new Warehouse { Code = "KHO-NGT", Name = "Kho cấp phát ngoại trú", Type = WarehouseType.Outpatient };
        var whIn = new Warehouse { Code = "KHO-NT", Name = "Kho cấp phát nội trú", Type = WarehouseType.Inpatient };
        db.Warehouses.AddRange(whMain, whOut, whIn);
        var sup1 = new Supplier { Code = "NCC01", Name = "Công ty CP Dược phẩm Trung ương CPC1", TaxCode = "0100109385", Address = "87 Nguyễn Văn Trỗi, Hà Nội", Phone = "024 3852 3333" };
        var sup2 = new Supplier { Code = "NCC02", Name = "Công ty TNHH MTV Dược Sài Gòn (Sapharco)", TaxCode = "0300483319", Address = "18–20 Nguyễn Trường Tộ, TP. Hồ Chí Minh", Phone = "028 3829 2627" };
        db.Suppliers.AddRange(sup1, sup2);
        await db.SaveChangesAsync();

        // ---------------- Tồn kho đầu kỳ: nhập kho chính rồi chuyển một phần sang kho cấp phát
        var admin = await db.Users.FirstAsync(u => u.Username == "duoc");
        var seq = 0;
        StockTransaction Tx(StockTxType type, Warehouse wh, Warehouse? counter, string prefix, string note) => new()
        {
            Number = $"{prefix}{now:yyMM}-{++seq:0000}", Date = now, Type = type, WarehouseId = wh.Id, CounterWarehouseId = counter?.Id,
            SupplierId = type == StockTxType.Receipt ? sup1.Id : null, InvoiceNo = type == StockTxType.Receipt ? "HĐ 0001234" : null, Note = note, CreatedById = admin.Id
        };
        var receipt = Tx(StockTxType.Receipt, whMain, null, "PN", "Tồn kho đầu kỳ");
        var outs = new[] { (whOut, Tx(StockTxType.TransferOut, whMain, whOut, "XC", "Cấp cho kho ngoại trú"), Tx(StockTxType.TransferIn, whOut, whMain, "NC", "Nhận từ kho chính")),
                           (whIn, Tx(StockTxType.TransferOut, whMain, whIn, "XC", "Cấp cho kho nội trú"), Tx(StockTxType.TransferIn, whIn, whMain, "NC", "Nhận từ kho chính")) };
        var rnd = new Random(42);
        foreach (var d in drugs)
        {
            var qty = d.Unit is "Lọ" or "Chai" ? 400 : 5000;
            var lots = new[] { (Lot: $"L{rnd.Next(1000, 9999)}A", Exp: now.Date.AddMonths(rnd.Next(14, 30)), Qty: qty * 0.6m),
                               (Lot: $"L{rnd.Next(1000, 9999)}B", Exp: now.Date.AddDays(rnd.Next(40, 80)), Qty: qty * 0.4m) };
            foreach (var l in lots)
            {
                var cost = Math.Round(d.Price * 0.85m, 0);
                var main = new DrugLot { WarehouseId = whMain.Id, DrugId = d.Id, LotNo = l.Lot, ExpiryDate = l.Exp, Quantity = l.Qty, UnitCost = cost };
                db.DrugLots.Add(main);
                receipt.Lines.Add(new StockTransactionLine { DrugId = d.Id, DrugLot = main, LotNo = l.Lot, ExpiryDate = l.Exp, Quantity = l.Qty, UnitCost = cost });
                foreach (var (wh, txOut, txIn) in outs)
                {
                    var q = Math.Round(l.Qty * 0.25m, 0);
                    main.Quantity -= q;
                    var dest = new DrugLot { WarehouseId = wh.Id, DrugId = d.Id, LotNo = l.Lot, ExpiryDate = l.Exp, Quantity = q, UnitCost = cost };
                    db.DrugLots.Add(dest);
                    txOut.Lines.Add(new StockTransactionLine { DrugId = d.Id, DrugLot = main, LotNo = l.Lot, ExpiryDate = l.Exp, Quantity = -q, UnitCost = cost });
                    txIn.Lines.Add(new StockTransactionLine { DrugId = d.Id, DrugLot = dest, LotNo = l.Lot, ExpiryDate = l.Exp, Quantity = q, UnitCost = cost });
                }
            }
        }
        db.StockTransactions.Add(receipt);
        foreach (var (_, o, i) in outs) { db.StockTransactions.Add(o); db.StockTransactions.Add(i); }

        // ---------------- Bệnh nhân mẫu
        db.Patients.AddRange(
            new Patient { Code = $"BN{now:yy}000001", FullName = "NGUYỄN VĂN AN", DateOfBirth = new DateTime(1962, 5, 14), Gender = Gender.Male, IdentityNo = "079062001234", Phone = "0903123456", Address = "45 Lê Lợi, Phường Sài Gòn, TP. Hồ Chí Minh", Occupation = "Hưu trí", InsuranceCardNo = "HT3797912345678", InsuranceFacility = "79999", InsuranceFrom = new DateTime(now.Year, 1, 1), InsuranceTo = new DateTime(now.Year + 1, 12, 31), CreatedAt = now },
            new Patient { Code = $"BN{now:yy}000002", FullName = "TRẦN THỊ BÌNH", DateOfBirth = new DateTime(1985, 11, 2), Gender = Gender.Female, IdentityNo = "079185004567", Phone = "0918765432", Address = "12 Nguyễn Huệ, Phường Sài Gòn, TP. Hồ Chí Minh", Occupation = "Nhân viên văn phòng", Allergies = "Amoxicillin (nổi mề đay)", InsuranceCardNo = "DN4797923456789", InsuranceFacility = "79024", InsuranceFrom = new DateTime(now.Year, 1, 1), InsuranceTo = new DateTime(now.Year, 12, 31), CreatedAt = now },
            new Patient { Code = $"BN{now:yy}000003", FullName = "LÊ HOÀNG CHÂU", DateOfBirth = new DateTime(2019, 3, 20), Gender = Gender.Male, Phone = "0987111222", Address = "88 Trần Hưng Đạo, Phường Cầu Ông Lãnh, TP. Hồ Chí Minh", RelativeName = "Lê Văn Dũng (bố)", RelativePhone = "0987111222", InsuranceCardNo = "TE1797934567890", InsuranceFacility = "79999", InsuranceFrom = new DateTime(2019, 3, 20), InsuranceTo = new DateTime(2025, 3, 19), CreatedAt = now },
            new Patient { Code = $"BN{now:yy}000004", FullName = "PHẠM MINH ĐỨC", DateOfBirth = new DateTime(1995, 8, 9), Gender = Gender.Male, IdentityNo = "079095007890", Phone = "0909888777", Address = "200 Võ Văn Kiệt, Phường Cầu Ông Lãnh, TP. Hồ Chí Minh", Occupation = "Kỹ sư", CreatedAt = now });
        await db.SaveChangesAsync();
    }
}

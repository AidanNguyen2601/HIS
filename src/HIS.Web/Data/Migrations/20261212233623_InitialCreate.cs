using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261212233623_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UserId = table.Column<int>(type: "integer", nullable: true),
                Username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Entity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                EntityId = table.Column<int>(type: "integer", nullable: true),
                PatientId = table.Column<int>(type: "integer", nullable: true),
                Detail = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Ip = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                HasBeds = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DrugInteractions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                IngredientA = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                IngredientB = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Severity = table.Column<int>(type: "integer", nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DrugInteractions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Drugs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ActiveIngredient = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Strength = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Unit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Route = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                RegistrationNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Manufacturer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsBhyt = table.Column<bool>(type: "boolean", nullable: false),
                BhytRatePct = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                MinStock = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Drugs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Icds",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Chapter = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Icds", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Patients",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                DateOfBirth = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Gender = table.Column<int>(type: "integer", nullable: false),
                IdentityNo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Ethnicity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Occupation = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Allergies = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RelativeName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                RelativePhone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                InsuranceCardNo = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                InsuranceFacility = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                InsuranceFrom = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                InsuranceTo = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Suppliers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                TaxCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Suppliers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Warehouses",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Warehouses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Rooms",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Rooms", x => x.Id);
                table.ForeignKey(
                    name: "FK_Rooms_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Services",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Group = table.Column<int>(type: "integer", nullable: false),
                Unit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                BhytPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                FeePrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsBhyt = table.Column<bool>(type: "boolean", nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Services", x => x.Id);
                table.ForeignKey(
                    name: "FK_Services_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Title = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                PractitionerCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                LastLoginAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
                table.ForeignKey(
                    name: "FK_Users_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DrugLots",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                WarehouseId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                LotNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                ExpiryDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DrugLots", x => x.Id);
                table.ForeignKey(
                    name: "FK_DrugLots_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DrugLots_Warehouses_WarehouseId",
                    column: x => x.WarehouseId,
                    principalTable: "Warehouses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Beds",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RoomId = table.Column<int>(type: "integer", nullable: false),
                ServiceItemId = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Beds", x => x.Id);
                table.ForeignKey(
                    name: "FK_Beds_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Beds_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LabParameters",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ServiceItemId = table.Column<int>(type: "integer", nullable: false),
                Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Unit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                RefLow = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                RefHigh = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                RefText = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                SortOrder = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LabParameters", x => x.Id);
                table.ForeignKey(
                    name: "FK_LabParameters_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BhytBatches",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                Month = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedById = table.Column<int>(type: "integer", nullable: true),
                RecordCount = table.Column<int>(type: "integer", nullable: false),
                TotalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalInsurance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                FileName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Xml = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BhytBatches", x => x.Id);
                table.ForeignKey(
                    name: "FK_BhytBatches_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Encounters",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PatientId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                Category = table.Column<int>(type: "integer", nullable: false),
                IsEmergency = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                ReceivedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ReceivedById = table.Column<int>(type: "integer", nullable: true),
                CardNo = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                CardFacility = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                CardFrom = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CardTo = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                BenefitPct = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsRightRoute = table.Column<bool>(type: "boolean", nullable: false),
                ReferralFrom = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                ExamRoomId = table.Column<int>(type: "integer", nullable: true),
                QueueNo = table.Column<int>(type: "integer", nullable: false),
                DoctorId = table.Column<int>(type: "integer", nullable: true),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                History = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Examination = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                ExamStartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                MainIcdId = table.Column<int>(type: "integer", nullable: true),
                SecondaryIcds = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                DiagnosisText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Conclusion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Advice = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Result = table.Column<int>(type: "integer", nullable: true),
                DischargeType = table.Column<int>(type: "integer", nullable: true),
                TransferTo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                EndedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                AdmittedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                TreatmentMethod = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                DischargeCondition = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                SettledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                SettledById = table.Column<int>(type: "integer", nullable: true),
                TotalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                BhytCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                InsurancePays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PatientCoPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PatientSelfPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AppliedBenefitPct = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                BhytBatchId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Encounters", x => x.Id);
                table.ForeignKey(
                    name: "FK_Encounters_BhytBatches_BhytBatchId",
                    column: x => x.BhytBatchId,
                    principalTable: "BhytBatches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Icds_MainIcdId",
                    column: x => x.MainIcdId,
                    principalTable: "Icds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Rooms_ExamRoomId",
                    column: x => x.ExamRoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Users_ReceivedById",
                    column: x => x.ReceivedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Encounters_Users_SettledById",
                    column: x => x.SettledById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BedAssignments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                BedId = table.Column<int>(type: "integer", nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: false),
                FromAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ToAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BedAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_BedAssignments_Beds_BedId",
                    column: x => x.BedId,
                    principalTable: "Beds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BedAssignments_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BedAssignments_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DepartmentTransfers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                FromDepartmentId = table.Column<int>(type: "integer", nullable: false),
                ToDepartmentId = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ById = table.Column<int>(type: "integer", nullable: true),
                Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DepartmentTransfers", x => x.Id);
                table.ForeignKey(
                    name: "FK_DepartmentTransfers_Departments_FromDepartmentId",
                    column: x => x.FromDepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DepartmentTransfers_Departments_ToDepartmentId",
                    column: x => x.ToDepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DepartmentTransfers_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DepartmentTransfers_Users_ById",
                    column: x => x.ById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Method = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PaidAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CashierId = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                CancelReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Payments_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Payments_Users_CashierId",
                    column: x => x.CashierId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Prescriptions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                PrescribedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DoctorId = table.Column<int>(type: "integer", nullable: true),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                WarehouseId = table.Column<int>(type: "integer", nullable: false),
                Days = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                DispensedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                DispensedById = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Prescriptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Prescriptions_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_Users_DispensedById",
                    column: x => x.DispensedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_Warehouses_WarehouseId",
                    column: x => x.WarehouseId,
                    principalTable: "Warehouses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ServiceOrders",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                OrderedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DoctorId = table.Column<int>(type: "integer", nullable: true),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ServiceOrders", x => x.Id);
                table.ForeignKey(
                    name: "FK_ServiceOrders_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ServiceOrders_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ServiceOrders_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TreatmentNotes",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                NoteAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DoctorId = table.Column<int>(type: "integer", nullable: true),
                Progress = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                Orders = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                Care = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TreatmentNotes", x => x.Id);
                table.ForeignKey(
                    name: "FK_TreatmentNotes_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TreatmentNotes_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Vitals",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                MeasuredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Pulse = table.Column<int>(type: "integer", nullable: true),
                Temperature = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                Systolic = table.Column<int>(type: "integer", nullable: true),
                Diastolic = table.Column<int>(type: "integer", nullable: true),
                RespiratoryRate = table.Column<int>(type: "integer", nullable: true),
                SpO2 = table.Column<int>(type: "integer", nullable: true),
                Weight = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                Height = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                MeasuredById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vitals", x => x.Id);
                table.ForeignKey(
                    name: "FK_Vitals_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Vitals_Users_MeasuredById",
                    column: x => x.MeasuredById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Charges",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                Source = table.Column<int>(type: "integer", nullable: false),
                ServiceItemId = table.Column<int>(type: "integer", nullable: true),
                DrugId = table.Column<int>(type: "integer", nullable: true),
                ServiceOrderItemId = table.Column<int>(type: "integer", nullable: true),
                PrescriptionItemId = table.Column<int>(type: "integer", nullable: true),
                BedId = table.Column<int>(type: "integer", nullable: true),
                Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                Unit = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                XmlGroup = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                BhytUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsBhytCovered = table.Column<bool>(type: "boolean", nullable: false),
                BhytRatePct = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                DoctorId = table.Column<int>(type: "integer", nullable: true),
                OrderedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                PrepaymentId = table.Column<int>(type: "integer", nullable: true),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                BhytAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                InsurancePays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PatientCoPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PatientSelfPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Charges", x => x.Id);
                table.ForeignKey(
                    name: "FK_Charges_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Charges_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Charges_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Charges_Payments_PrepaymentId",
                    column: x => x.PrepaymentId,
                    principalTable: "Payments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Charges_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Charges_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PrescriptionItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PrescriptionId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Dosage = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PrescriptionItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_PrescriptionItems_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PrescriptionItems_Prescriptions_PrescriptionId",
                    column: x => x.PrescriptionId,
                    principalTable: "Prescriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockTransactions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Date = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                WarehouseId = table.Column<int>(type: "integer", nullable: false),
                CounterWarehouseId = table.Column<int>(type: "integer", nullable: true),
                SupplierId = table.Column<int>(type: "integer", nullable: true),
                InvoiceNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                PrescriptionId = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockTransactions", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockTransactions_Prescriptions_PrescriptionId",
                    column: x => x.PrescriptionId,
                    principalTable: "Prescriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockTransactions_Suppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalTable: "Suppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockTransactions_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockTransactions_Warehouses_CounterWarehouseId",
                    column: x => x.CounterWarehouseId,
                    principalTable: "Warehouses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockTransactions_Warehouses_WarehouseId",
                    column: x => x.WarehouseId,
                    principalTable: "Warehouses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OrderItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ServiceOrderId = table.Column<int>(type: "integer", nullable: false),
                ServiceItemId = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PerformedById = table.Column<int>(type: "integer", nullable: true),
                ResultAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ResultText = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                Conclusion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                ApprovedById = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrderItems_ServiceOrders_ServiceOrderId",
                    column: x => x.ServiceOrderId,
                    principalTable: "ServiceOrders",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OrderItems_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OrderItems_Users_ApprovedById",
                    column: x => x.ApprovedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OrderItems_Users_PerformedById",
                    column: x => x.PerformedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockLines",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                StockTransactionId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                DrugLotId = table.Column<int>(type: "integer", nullable: true),
                LotNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                ExpiryDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UnitCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_StockLines_DrugLots_DrugLotId",
                    column: x => x.DrugLotId,
                    principalTable: "DrugLots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockLines_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StockLines_StockTransactions_StockTransactionId",
                    column: x => x.StockTransactionId,
                    principalTable: "StockTransactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LabResults",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ServiceOrderItemId = table.Column<int>(type: "integer", nullable: false),
                LabParameterId = table.Column<int>(type: "integer", nullable: false),
                Value = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Flag = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LabResults", x => x.Id);
                table.ForeignKey(
                    name: "FK_LabResults_LabParameters_LabParameterId",
                    column: x => x.LabParameterId,
                    principalTable: "LabParameters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LabResults_OrderItems_ServiceOrderItemId",
                    column: x => x.ServiceOrderItemId,
                    principalTable: "OrderItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_At",
            table: "AuditLogs",
            column: "At");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_PatientId",
            table: "AuditLogs",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_BedAssignments_BedId",
            table: "BedAssignments",
            column: "BedId");

        migrationBuilder.CreateIndex(
            name: "IX_BedAssignments_DepartmentId",
            table: "BedAssignments",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_BedAssignments_EncounterId",
            table: "BedAssignments",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Beds_Code",
            table: "Beds",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Beds_RoomId",
            table: "Beds",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Beds_ServiceItemId",
            table: "Beds",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_BhytBatches_CreatedById",
            table: "BhytBatches",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_BhytBatches_Number",
            table: "BhytBatches",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Charges_DepartmentId",
            table: "Charges",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Charges_DoctorId",
            table: "Charges",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_Charges_DrugId",
            table: "Charges",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_Charges_EncounterId",
            table: "Charges",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Charges_PrepaymentId",
            table: "Charges",
            column: "PrepaymentId");

        migrationBuilder.CreateIndex(
            name: "IX_Charges_ServiceItemId",
            table: "Charges",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_Code",
            table: "Departments",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DepartmentTransfers_ById",
            table: "DepartmentTransfers",
            column: "ById");

        migrationBuilder.CreateIndex(
            name: "IX_DepartmentTransfers_EncounterId",
            table: "DepartmentTransfers",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_DepartmentTransfers_FromDepartmentId",
            table: "DepartmentTransfers",
            column: "FromDepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_DepartmentTransfers_ToDepartmentId",
            table: "DepartmentTransfers",
            column: "ToDepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_DrugLots_DrugId",
            table: "DrugLots",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_DrugLots_WarehouseId_DrugId_LotNo_ExpiryDate",
            table: "DrugLots",
            columns: new[] { "WarehouseId", "DrugId", "LotNo", "ExpiryDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Drugs_Code",
            table: "Drugs",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_BhytBatchId",
            table: "Encounters",
            column: "BhytBatchId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_DepartmentId",
            table: "Encounters",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_DoctorId",
            table: "Encounters",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_ExamRoomId",
            table: "Encounters",
            column: "ExamRoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_MainIcdId",
            table: "Encounters",
            column: "MainIcdId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_Number",
            table: "Encounters",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_PatientId",
            table: "Encounters",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_ReceivedAt",
            table: "Encounters",
            column: "ReceivedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_ReceivedById",
            table: "Encounters",
            column: "ReceivedById");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_SettledById",
            table: "Encounters",
            column: "SettledById");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_Status_Type",
            table: "Encounters",
            columns: new[] { "Status", "Type" });

        migrationBuilder.CreateIndex(
            name: "IX_Icds_Code",
            table: "Icds",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LabParameters_ServiceItemId",
            table: "LabParameters",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_LabResults_LabParameterId",
            table: "LabResults",
            column: "LabParameterId");

        migrationBuilder.CreateIndex(
            name: "IX_LabResults_ServiceOrderItemId",
            table: "LabResults",
            column: "ServiceOrderItemId");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItems_ApprovedById",
            table: "OrderItems",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItems_PerformedById",
            table: "OrderItems",
            column: "PerformedById");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItems_ServiceItemId",
            table: "OrderItems",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItems_ServiceOrderId",
            table: "OrderItems",
            column: "ServiceOrderId");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_Code",
            table: "Patients",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Patients_IdentityNo",
            table: "Patients",
            column: "IdentityNo");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_InsuranceCardNo",
            table: "Patients",
            column: "InsuranceCardNo");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_Phone",
            table: "Patients",
            column: "Phone");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_CashierId",
            table: "Payments",
            column: "CashierId");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_EncounterId",
            table: "Payments",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_Number",
            table: "Payments",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PrescriptionItems_DrugId",
            table: "PrescriptionItems",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_PrescriptionItems_PrescriptionId",
            table: "PrescriptionItems",
            column: "PrescriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_DepartmentId",
            table: "Prescriptions",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_DispensedById",
            table: "Prescriptions",
            column: "DispensedById");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_DoctorId",
            table: "Prescriptions",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_EncounterId",
            table: "Prescriptions",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_Number",
            table: "Prescriptions",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_WarehouseId",
            table: "Prescriptions",
            column: "WarehouseId");

        migrationBuilder.CreateIndex(
            name: "IX_Rooms_Code",
            table: "Rooms",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Rooms_DepartmentId",
            table: "Rooms",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ServiceOrders_DepartmentId",
            table: "ServiceOrders",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ServiceOrders_DoctorId",
            table: "ServiceOrders",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_ServiceOrders_EncounterId",
            table: "ServiceOrders",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_ServiceOrders_Number",
            table: "ServiceOrders",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Services_Code",
            table: "Services",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Services_DepartmentId",
            table: "Services",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_StockLines_DrugId",
            table: "StockLines",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_StockLines_DrugLotId",
            table: "StockLines",
            column: "DrugLotId");

        migrationBuilder.CreateIndex(
            name: "IX_StockLines_StockTransactionId",
            table: "StockLines",
            column: "StockTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_CounterWarehouseId",
            table: "StockTransactions",
            column: "CounterWarehouseId");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_CreatedById",
            table: "StockTransactions",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_Number",
            table: "StockTransactions",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_PrescriptionId",
            table: "StockTransactions",
            column: "PrescriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_SupplierId",
            table: "StockTransactions",
            column: "SupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_WarehouseId",
            table: "StockTransactions",
            column: "WarehouseId");

        migrationBuilder.CreateIndex(
            name: "IX_Suppliers_Code",
            table: "Suppliers",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentNotes_DoctorId",
            table: "TreatmentNotes",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_TreatmentNotes_EncounterId",
            table: "TreatmentNotes",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_DepartmentId",
            table: "Users",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_Username",
            table: "Users",
            column: "Username",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vitals_EncounterId",
            table: "Vitals",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Vitals_MeasuredById",
            table: "Vitals",
            column: "MeasuredById");

        migrationBuilder.CreateIndex(
            name: "IX_Warehouses_Code",
            table: "Warehouses",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "BedAssignments");

        migrationBuilder.DropTable(
            name: "Charges");

        migrationBuilder.DropTable(
            name: "DepartmentTransfers");

        migrationBuilder.DropTable(
            name: "DrugInteractions");

        migrationBuilder.DropTable(
            name: "LabResults");

        migrationBuilder.DropTable(
            name: "PrescriptionItems");

        migrationBuilder.DropTable(
            name: "StockLines");

        migrationBuilder.DropTable(
            name: "TreatmentNotes");

        migrationBuilder.DropTable(
            name: "Vitals");

        migrationBuilder.DropTable(
            name: "Beds");

        migrationBuilder.DropTable(
            name: "Payments");

        migrationBuilder.DropTable(
            name: "LabParameters");

        migrationBuilder.DropTable(
            name: "OrderItems");

        migrationBuilder.DropTable(
            name: "DrugLots");

        migrationBuilder.DropTable(
            name: "StockTransactions");

        migrationBuilder.DropTable(
            name: "ServiceOrders");

        migrationBuilder.DropTable(
            name: "Services");

        migrationBuilder.DropTable(
            name: "Drugs");

        migrationBuilder.DropTable(
            name: "Prescriptions");

        migrationBuilder.DropTable(
            name: "Suppliers");

        migrationBuilder.DropTable(
            name: "Encounters");

        migrationBuilder.DropTable(
            name: "Warehouses");

        migrationBuilder.DropTable(
            name: "BhytBatches");

        migrationBuilder.DropTable(
            name: "Icds");

        migrationBuilder.DropTable(
            name: "Patients");

        migrationBuilder.DropTable(
            name: "Rooms");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.DropTable(
            name: "Departments");
    }
}

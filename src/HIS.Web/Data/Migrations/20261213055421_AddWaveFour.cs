using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213055421_AddWaveFour : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BloodGroup",
            table: "Patients",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "AntibioticTier",
            table: "Drugs",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "AntibioticRequests",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PrescriptionId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                Indication = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                RequestedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                ReviewedById = table.Column<int>(type: "integer", nullable: true),
                ReviewedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ReviewNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AntibioticRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_AntibioticRequests_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AntibioticRequests_Prescriptions_PrescriptionId",
                    column: x => x.PrescriptionId,
                    principalTable: "Prescriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AntibioticRequests_Users_ReviewedById",
                    column: x => x.ReviewedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BloodUnits",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Component = table.Column<int>(type: "integer", nullable: false),
                Group = table.Column<int>(type: "integer", nullable: false),
                VolumeMl = table.Column<int>(type: "integer", nullable: false),
                ExpiryDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Source = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                ReceivedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DiscardReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BloodUnits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Equipments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: true),
                Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Serial = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                PurchasedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                MaintenanceMonths = table.Column<int>(type: "integer", nullable: false),
                NextMaintenance = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CalibrationMonths = table.Column<int>(type: "integer", nullable: false),
                NextCalibration = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Equipments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Equipments_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Vaccinations",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientId = table.Column<int>(type: "integer", nullable: false),
                Vaccine = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                DoseNo = table.Column<int>(type: "integer", nullable: false),
                LotNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                ExpiryDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ScreeningNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Eligible = table.Column<bool>(type: "boolean", nullable: false),
                ScreenedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ScreenedById = table.Column<int>(type: "integer", nullable: false),
                GivenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                GivenById = table.Column<int>(type: "integer", nullable: true),
                Site = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Reaction = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                NextDueDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                CancelReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vaccinations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Vaccinations_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Vaccinations_Users_GivenById",
                    column: x => x.GivenById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Vaccinations_Users_ScreenedById",
                    column: x => x.ScreenedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Transfusions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                BloodUnitId = table.Column<int>(type: "integer", nullable: false),
                Crossmatch = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CrossmatchCompatible = table.Column<bool>(type: "boolean", nullable: false),
                IssuedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                IssuedById = table.Column<int>(type: "integer", nullable: false),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                EndedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                NurseId = table.Column<int>(type: "integer", nullable: true),
                CheckerId = table.Column<int>(type: "integer", nullable: true),
                Reaction = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Transfusions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Transfusions_BloodUnits_BloodUnitId",
                    column: x => x.BloodUnitId,
                    principalTable: "BloodUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transfusions_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transfusions_Users_CheckerId",
                    column: x => x.CheckerId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transfusions_Users_IssuedById",
                    column: x => x.IssuedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transfusions_Users_NurseId",
                    column: x => x.NurseId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EquipmentLogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EquipmentId = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                Date = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Cost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreatedById = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EquipmentLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_EquipmentLogs_Equipments_EquipmentId",
                    column: x => x.EquipmentId,
                    principalTable: "Equipments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EquipmentLogs_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AntibioticRequests_DrugId",
            table: "AntibioticRequests",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_AntibioticRequests_PrescriptionId_DrugId",
            table: "AntibioticRequests",
            columns: new[] { "PrescriptionId", "DrugId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AntibioticRequests_ReviewedById",
            table: "AntibioticRequests",
            column: "ReviewedById");

        migrationBuilder.CreateIndex(
            name: "IX_BloodUnits_Code",
            table: "BloodUnits",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentLogs_CreatedById",
            table: "EquipmentLogs",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_EquipmentLogs_EquipmentId",
            table: "EquipmentLogs",
            column: "EquipmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Equipments_Code",
            table: "Equipments",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Equipments_DepartmentId",
            table: "Equipments",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Transfusions_BloodUnitId",
            table: "Transfusions",
            column: "BloodUnitId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Transfusions_CheckerId",
            table: "Transfusions",
            column: "CheckerId");

        migrationBuilder.CreateIndex(
            name: "IX_Transfusions_EncounterId",
            table: "Transfusions",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Transfusions_IssuedById",
            table: "Transfusions",
            column: "IssuedById");

        migrationBuilder.CreateIndex(
            name: "IX_Transfusions_NurseId",
            table: "Transfusions",
            column: "NurseId");

        migrationBuilder.CreateIndex(
            name: "IX_Vaccinations_GivenById",
            table: "Vaccinations",
            column: "GivenById");

        migrationBuilder.CreateIndex(
            name: "IX_Vaccinations_NextDueDate",
            table: "Vaccinations",
            column: "NextDueDate");

        migrationBuilder.CreateIndex(
            name: "IX_Vaccinations_PatientId",
            table: "Vaccinations",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Vaccinations_ScreenedById",
            table: "Vaccinations",
            column: "ScreenedById");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AntibioticRequests");

        migrationBuilder.DropTable(
            name: "EquipmentLogs");

        migrationBuilder.DropTable(
            name: "Transfusions");

        migrationBuilder.DropTable(
            name: "Vaccinations");

        migrationBuilder.DropTable(
            name: "Equipments");

        migrationBuilder.DropTable(
            name: "BloodUnits");

        migrationBuilder.DropColumn(
            name: "BloodGroup",
            table: "Patients");

        migrationBuilder.DropColumn(
            name: "AntibioticTier",
            table: "Drugs");
    }
}

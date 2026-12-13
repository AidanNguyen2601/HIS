using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213043638_AddWaveOneTwo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "TotpLastStep",
            table: "Users",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<string>(
            name: "TotpSecret",
            table: "Users",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "SourceTransactionId",
            table: "StockTransactions",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "ConfirmedAt",
            table: "Payments",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ConfirmedById",
            table: "Payments",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "InvoiceNo",
            table: "Payments",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "MergedIntoId",
            table: "Patients",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CertificateData",
            table: "EncounterSignatures",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CertificateSubject",
            table: "EncounterSignatures",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DigitalSignature",
            table: "EncounterSignatures",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsControlled",
            table: "Drugs",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "Administrations",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                PrescriptionItemId = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                NurseId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Administrations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Administrations_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Administrations_PrescriptionItems_PrescriptionItemId",
                    column: x => x.PrescriptionItemId,
                    principalTable: "PrescriptionItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Administrations_Users_NurseId",
                    column: x => x.NurseId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Archives",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                ArchiveNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ArchivedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ArchivedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Archives", x => x.Id);
                table.ForeignKey(
                    name: "FK_Archives_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Archives_Users_ArchivedById",
                    column: x => x.ArchivedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "BhytRejections",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                Response = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RecordedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                RecordedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BhytRejections", x => x.Id);
                table.ForeignKey(
                    name: "FK_BhytRejections_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_BhytRejections_Users_RecordedById",
                    column: x => x.RecordedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CashShifts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                CashierId = table.Column<int>(type: "integer", nullable: false),
                OpenedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                OpeningFloat = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ClosedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ExpectedCash = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CountedCash = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CardTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TransferTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CashShifts", x => x.Id);
                table.ForeignKey(
                    name: "FK_CashShifts_Users_CashierId",
                    column: x => x.CashierId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ClinicalForms",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                DataJson = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedById = table.Column<int>(type: "integer", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                IsCancelled = table.Column<bool>(type: "boolean", nullable: false),
                CancelReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClinicalForms", x => x.Id);
                table.ForeignKey(
                    name: "FK_ClinicalForms_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ClinicalForms_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PriceSchedules",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ServiceItemId = table.Column<int>(type: "integer", nullable: true),
                DrugId = table.Column<int>(type: "integer", nullable: true),
                EffectiveFrom = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                BhytPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                FeePrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AppliedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PriceSchedules", x => x.Id);
                table.ForeignKey(
                    name: "FK_PriceSchedules_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PriceSchedules_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PriceSchedules_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProcedureCodes",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProcedureCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Requisitions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                DepartmentId = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedById = table.Column<int>(type: "integer", nullable: true),
                HandledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                HandledById = table.Column<int>(type: "integer", nullable: true),
                StockTransactionId = table.Column<int>(type: "integer", nullable: true),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Requisitions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Requisitions_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requisitions_StockTransactions_StockTransactionId",
                    column: x => x.StockTransactionId,
                    principalTable: "StockTransactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requisitions_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Requisitions_Users_HandledById",
                    column: x => x.HandledById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ArchiveLoans",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                MedicalArchiveId = table.Column<int>(type: "integer", nullable: false),
                Borrower = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Purpose = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                BorrowedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DueAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ReturnedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ArchiveLoans", x => x.Id);
                table.ForeignKey(
                    name: "FK_ArchiveLoans_Archives_MedicalArchiveId",
                    column: x => x.MedicalArchiveId,
                    principalTable: "Archives",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DrugRequisitionLine",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DrugRequisitionId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DrugRequisitionLine", x => x.Id);
                table.ForeignKey(
                    name: "FK_DrugRequisitionLine_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DrugRequisitionLine_Requisitions_DrugRequisitionId",
                    column: x => x.DrugRequisitionId,
                    principalTable: "Requisitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Patients_MergedIntoId",
            table: "Patients",
            column: "MergedIntoId");

        migrationBuilder.CreateIndex(
            name: "IX_Administrations_EncounterId",
            table: "Administrations",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Administrations_NurseId",
            table: "Administrations",
            column: "NurseId");

        migrationBuilder.CreateIndex(
            name: "IX_Administrations_PrescriptionItemId",
            table: "Administrations",
            column: "PrescriptionItemId");

        migrationBuilder.CreateIndex(
            name: "IX_ArchiveLoans_MedicalArchiveId",
            table: "ArchiveLoans",
            column: "MedicalArchiveId");

        migrationBuilder.CreateIndex(
            name: "IX_Archives_ArchivedById",
            table: "Archives",
            column: "ArchivedById");

        migrationBuilder.CreateIndex(
            name: "IX_Archives_ArchiveNo",
            table: "Archives",
            column: "ArchiveNo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Archives_EncounterId",
            table: "Archives",
            column: "EncounterId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BhytRejections_EncounterId",
            table: "BhytRejections",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_BhytRejections_RecordedById",
            table: "BhytRejections",
            column: "RecordedById");

        migrationBuilder.CreateIndex(
            name: "IX_CashShifts_CashierId",
            table: "CashShifts",
            column: "CashierId",
            unique: true,
            filter: "\"ClosedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CashShifts_Number",
            table: "CashShifts",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalForms_CreatedById",
            table: "ClinicalForms",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalForms_EncounterId",
            table: "ClinicalForms",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_ClinicalForms_Number",
            table: "ClinicalForms",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DrugRequisitionLine_DrugId",
            table: "DrugRequisitionLine",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_DrugRequisitionLine_DrugRequisitionId",
            table: "DrugRequisitionLine",
            column: "DrugRequisitionId");

        migrationBuilder.CreateIndex(
            name: "IX_PriceSchedules_CreatedById",
            table: "PriceSchedules",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_PriceSchedules_DrugId",
            table: "PriceSchedules",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_PriceSchedules_ServiceItemId",
            table: "PriceSchedules",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_ProcedureCodes_Code",
            table: "ProcedureCodes",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Requisitions_CreatedById",
            table: "Requisitions",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Requisitions_DepartmentId",
            table: "Requisitions",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Requisitions_HandledById",
            table: "Requisitions",
            column: "HandledById");

        migrationBuilder.CreateIndex(
            name: "IX_Requisitions_Number",
            table: "Requisitions",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Requisitions_StockTransactionId",
            table: "Requisitions",
            column: "StockTransactionId");

        migrationBuilder.AddForeignKey(
            name: "FK_Patients_Patients_MergedIntoId",
            table: "Patients",
            column: "MergedIntoId",
            principalTable: "Patients",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Patients_Patients_MergedIntoId",
            table: "Patients");

        migrationBuilder.DropTable(
            name: "Administrations");

        migrationBuilder.DropTable(
            name: "ArchiveLoans");

        migrationBuilder.DropTable(
            name: "BhytRejections");

        migrationBuilder.DropTable(
            name: "CashShifts");

        migrationBuilder.DropTable(
            name: "ClinicalForms");

        migrationBuilder.DropTable(
            name: "DrugRequisitionLine");

        migrationBuilder.DropTable(
            name: "PriceSchedules");

        migrationBuilder.DropTable(
            name: "ProcedureCodes");

        migrationBuilder.DropTable(
            name: "Archives");

        migrationBuilder.DropTable(
            name: "Requisitions");

        migrationBuilder.DropIndex(
            name: "IX_Patients_MergedIntoId",
            table: "Patients");

        migrationBuilder.DropColumn(
            name: "TotpLastStep",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "TotpSecret",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SourceTransactionId",
            table: "StockTransactions");

        migrationBuilder.DropColumn(
            name: "ConfirmedAt",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "ConfirmedById",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "InvoiceNo",
            table: "Payments");

        migrationBuilder.DropColumn(
            name: "MergedIntoId",
            table: "Patients");

        migrationBuilder.DropColumn(
            name: "CertificateData",
            table: "EncounterSignatures");

        migrationBuilder.DropColumn(
            name: "CertificateSubject",
            table: "EncounterSignatures");

        migrationBuilder.DropColumn(
            name: "DigitalSignature",
            table: "EncounterSignatures");

        migrationBuilder.DropColumn(
            name: "IsControlled",
            table: "Drugs");
    }
}

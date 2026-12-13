using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261212234825_AddOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "EncounterId",
            table: "StockTransactions",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TenderItemId",
            table: "StockLines",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "StudyUrl",
            table: "OrderItems",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsSupply",
            table: "Drugs",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "StockTransactionId",
            table: "Charges",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Appointments",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                PatientId = table.Column<int>(type: "integer", nullable: true),
                FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                RoomId = table.Column<int>(type: "integer", nullable: false),
                ScheduledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: true),
                CancelReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CreatedById = table.Column<int>(type: "integer", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Appointments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Appointments_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "QueueCalls",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RoomId = table.Column<int>(type: "integer", nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                CalledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CalledById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueCalls", x => x.Id);
                table.ForeignKey(
                    name: "FK_QueueCalls_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QueueCalls_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QueueCalls_Users_CalledById",
                    column: x => x.CalledById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Surgeries",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                ServiceOrderItemId = table.Column<int>(type: "integer", nullable: false),
                OperatingRoomId = table.Column<int>(type: "integer", nullable: false),
                ScheduledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                AnesthesiaMethod = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                PreDiagnosis = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                PostDiagnosis = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                Report = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                Complications = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                EndedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Surgeries", x => x.Id);
                table.ForeignKey(
                    name: "FK_Surgeries_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Surgeries_OrderItems_ServiceOrderItemId",
                    column: x => x.ServiceOrderItemId,
                    principalTable: "OrderItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Surgeries_Rooms_OperatingRoomId",
                    column: x => x.OperatingRoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Surgeries_Users_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TenderContracts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                SupplierId = table.Column<int>(type: "integer", nullable: false),
                DecisionNo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ValidFrom = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                ValidTo = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TenderContracts", x => x.Id);
                table.ForeignKey(
                    name: "FK_TenderContracts_Suppliers_SupplierId",
                    column: x => x.SupplierId,
                    principalTable: "Suppliers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SurgeryMembers",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                SurgeryId = table.Column<int>(type: "integer", nullable: false),
                UserId = table.Column<int>(type: "integer", nullable: false),
                Role = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SurgeryMembers", x => x.Id);
                table.ForeignKey(
                    name: "FK_SurgeryMembers_Surgeries_SurgeryId",
                    column: x => x.SurgeryId,
                    principalTable: "Surgeries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SurgeryMembers_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TenderItems",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TenderContractId = table.Column<int>(type: "integer", nullable: false),
                DrugId = table.Column<int>(type: "integer", nullable: false),
                Quantity = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TenderItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_TenderItems_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TenderItems_TenderContracts_TenderContractId",
                    column: x => x.TenderContractId,
                    principalTable: "TenderContracts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StockTransactions_EncounterId",
            table: "StockTransactions",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_StockLines_TenderItemId",
            table: "StockLines",
            column: "TenderItemId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_CreatedById",
            table: "Appointments",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_EncounterId",
            table: "Appointments",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_Number",
            table: "Appointments",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_PatientId",
            table: "Appointments",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_RoomId",
            table: "Appointments",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_ScheduledAt",
            table: "Appointments",
            column: "ScheduledAt");

        migrationBuilder.CreateIndex(
            name: "IX_QueueCalls_CalledAt",
            table: "QueueCalls",
            column: "CalledAt");

        migrationBuilder.CreateIndex(
            name: "IX_QueueCalls_CalledById",
            table: "QueueCalls",
            column: "CalledById");

        migrationBuilder.CreateIndex(
            name: "IX_QueueCalls_EncounterId",
            table: "QueueCalls",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_QueueCalls_RoomId",
            table: "QueueCalls",
            column: "RoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Surgeries_CreatedById",
            table: "Surgeries",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Surgeries_EncounterId",
            table: "Surgeries",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_Surgeries_OperatingRoomId",
            table: "Surgeries",
            column: "OperatingRoomId");

        migrationBuilder.CreateIndex(
            name: "IX_Surgeries_ScheduledAt",
            table: "Surgeries",
            column: "ScheduledAt");

        migrationBuilder.CreateIndex(
            name: "IX_Surgeries_ServiceOrderItemId",
            table: "Surgeries",
            column: "ServiceOrderItemId");

        migrationBuilder.CreateIndex(
            name: "IX_SurgeryMembers_SurgeryId",
            table: "SurgeryMembers",
            column: "SurgeryId");

        migrationBuilder.CreateIndex(
            name: "IX_SurgeryMembers_UserId",
            table: "SurgeryMembers",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_TenderContracts_Number",
            table: "TenderContracts",
            column: "Number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TenderContracts_SupplierId",
            table: "TenderContracts",
            column: "SupplierId");

        migrationBuilder.CreateIndex(
            name: "IX_TenderItems_DrugId",
            table: "TenderItems",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_TenderItems_TenderContractId",
            table: "TenderItems",
            column: "TenderContractId");

        migrationBuilder.AddForeignKey(
            name: "FK_StockLines_TenderItems_TenderItemId",
            table: "StockLines",
            column: "TenderItemId",
            principalTable: "TenderItems",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_StockTransactions_Encounters_EncounterId",
            table: "StockTransactions",
            column: "EncounterId",
            principalTable: "Encounters",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_StockLines_TenderItems_TenderItemId",
            table: "StockLines");

        migrationBuilder.DropForeignKey(
            name: "FK_StockTransactions_Encounters_EncounterId",
            table: "StockTransactions");

        migrationBuilder.DropTable(
            name: "Appointments");

        migrationBuilder.DropTable(
            name: "QueueCalls");

        migrationBuilder.DropTable(
            name: "SurgeryMembers");

        migrationBuilder.DropTable(
            name: "TenderItems");

        migrationBuilder.DropTable(
            name: "Surgeries");

        migrationBuilder.DropTable(
            name: "TenderContracts");

        migrationBuilder.DropIndex(
            name: "IX_StockTransactions_EncounterId",
            table: "StockTransactions");

        migrationBuilder.DropIndex(
            name: "IX_StockLines_TenderItemId",
            table: "StockLines");

        migrationBuilder.DropColumn(
            name: "EncounterId",
            table: "StockTransactions");

        migrationBuilder.DropColumn(
            name: "TenderItemId",
            table: "StockLines");

        migrationBuilder.DropColumn(
            name: "StudyUrl",
            table: "OrderItems");

        migrationBuilder.DropColumn(
            name: "IsSupply",
            table: "Drugs");

        migrationBuilder.DropColumn(
            name: "StockTransactionId",
            table: "Charges");
    }
}

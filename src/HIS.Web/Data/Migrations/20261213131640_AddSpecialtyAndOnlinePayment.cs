using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213131640_AddSpecialtyAndOnlinePayment : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Coverage",
            table: "Appointments",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "InsuranceCardNo",
            table: "Appointments",
            type: "character varying(15)",
            maxLength: 15,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "InsurerName",
            table: "Appointments",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PayToken",
            table: "Appointments",
            type: "character varying(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PolicyNo",
            table: "Appointments",
            type: "character varying(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ServiceItemId",
            table: "Appointments",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PaymentOrders",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                TxnRef = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                AppointmentId = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Gateway = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                PaidAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                GatewayNo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                ResponseCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                PaymentId = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentOrders", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaymentOrders_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentOrders_Payments_PaymentId",
                    column: x => x.PaymentId,
                    principalTable: "Payments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Specialties",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                ServiceItemId = table.Column<int>(type: "integer", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Specialties", x => x.Id);
                table.ForeignKey(
                    name: "FK_Specialties_Services_ServiceItemId",
                    column: x => x.ServiceItemId,
                    principalTable: "Services",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DoctorProfiles",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                SpecialtyId = table.Column<int>(type: "integer", nullable: true),
                Photo = table.Column<byte[]>(type: "bytea", nullable: true),
                PhotoType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                PhotoVersion = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_DoctorProfiles_Specialties_SpecialtyId",
                    column: x => x.SpecialtyId,
                    principalTable: "Specialties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DoctorProfiles_Users_Id",
                    column: x => x.Id,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_PayToken",
            table: "Appointments",
            column: "PayToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_ServiceItemId",
            table: "Appointments",
            column: "ServiceItemId");

        migrationBuilder.CreateIndex(
            name: "IX_DoctorProfiles_SpecialtyId",
            table: "DoctorProfiles",
            column: "SpecialtyId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentOrders_AppointmentId",
            table: "PaymentOrders",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentOrders_PaymentId",
            table: "PaymentOrders",
            column: "PaymentId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentOrders_TxnRef",
            table: "PaymentOrders",
            column: "TxnRef",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Specialties_ServiceItemId",
            table: "Specialties",
            column: "ServiceItemId");

        migrationBuilder.AddForeignKey(
            name: "FK_Appointments_Services_ServiceItemId",
            table: "Appointments",
            column: "ServiceItemId",
            principalTable: "Services",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Appointments_Services_ServiceItemId",
            table: "Appointments");

        migrationBuilder.DropTable(
            name: "DoctorProfiles");

        migrationBuilder.DropTable(
            name: "PaymentOrders");

        migrationBuilder.DropTable(
            name: "Specialties");

        migrationBuilder.DropIndex(
            name: "IX_Appointments_PayToken",
            table: "Appointments");

        migrationBuilder.DropIndex(
            name: "IX_Appointments_ServiceItemId",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "Coverage",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "InsuranceCardNo",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "InsurerName",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "PayToken",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "PolicyNo",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "ServiceItemId",
            table: "Appointments");
    }
}

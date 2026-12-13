using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213000356_AddPortalAndCds : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "OnOxygen",
            table: "Vitals",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<bool>(
            name: "ReducedConsciousness",
            table: "Vitals",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "PortalAccounts",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientId = table.Column<int>(type: "integer", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                ActivationHash = table.Column<string>(type: "text", nullable: true),
                ActivationExpiresAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                SecurityStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                FailedCount = table.Column<int>(type: "integer", nullable: false),
                LockedUntil = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastLoginAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                IssuedById = table.Column<int>(type: "integer", nullable: true),
                IssuedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_PortalAccounts_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PortalAccounts_Users_IssuedById",
                    column: x => x.IssuedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PortalAccounts_IssuedById",
            table: "PortalAccounts",
            column: "IssuedById");

        migrationBuilder.CreateIndex(
            name: "IX_PortalAccounts_PatientId",
            table: "PortalAccounts",
            column: "PatientId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PortalAccounts");

        migrationBuilder.DropColumn(
            name: "OnOxygen",
            table: "Vitals");

        migrationBuilder.DropColumn(
            name: "ReducedConsciousness",
            table: "Vitals");
    }
}

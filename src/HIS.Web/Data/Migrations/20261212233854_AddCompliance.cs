using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261212233854_AddCompliance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EncounterSignatures",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EncounterId = table.Column<int>(type: "integer", nullable: false),
                SignedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                SignedById = table.Column<int>(type: "integer", nullable: false),
                SignerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ContentHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Snapshot = table.Column<string>(type: "text", nullable: false),
                RevokedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                RevokedById = table.Column<int>(type: "integer", nullable: true),
                RevokeReason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EncounterSignatures", x => x.Id);
                table.ForeignKey(
                    name: "FK_EncounterSignatures_Encounters_EncounterId",
                    column: x => x.EncounterId,
                    principalTable: "Encounters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EncounterSignatures_Users_RevokedById",
                    column: x => x.RevokedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EncounterSignatures_Users_SignedById",
                    column: x => x.SignedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PatientConsents",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PatientId = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Granted = table.Column<bool>(type: "boolean", nullable: false),
                Method = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                RecordedById = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientConsents", x => x.Id);
                table.ForeignKey(
                    name: "FK_PatientConsents_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PatientConsents_Users_RecordedById",
                    column: x => x.RecordedById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RecordChanges",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                UserId = table.Column<int>(type: "integer", nullable: true),
                Username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                Entity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                EntityId = table.Column<int>(type: "integer", nullable: false),
                EncounterId = table.Column<int>(type: "integer", nullable: true),
                PatientId = table.Column<int>(type: "integer", nullable: true),
                Action = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                Changes = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RecordChanges", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EncounterSignatures_EncounterId",
            table: "EncounterSignatures",
            column: "EncounterId",
            unique: true,
            filter: "\"RevokedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_EncounterSignatures_RevokedById",
            table: "EncounterSignatures",
            column: "RevokedById");

        migrationBuilder.CreateIndex(
            name: "IX_EncounterSignatures_SignedById",
            table: "EncounterSignatures",
            column: "SignedById");

        migrationBuilder.CreateIndex(
            name: "IX_PatientConsents_PatientId",
            table: "PatientConsents",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_PatientConsents_RecordedById",
            table: "PatientConsents",
            column: "RecordedById");

        migrationBuilder.CreateIndex(
            name: "IX_RecordChanges_EncounterId",
            table: "RecordChanges",
            column: "EncounterId");

        migrationBuilder.CreateIndex(
            name: "IX_RecordChanges_PatientId",
            table: "RecordChanges",
            column: "PatientId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EncounterSignatures");

        migrationBuilder.DropTable(
            name: "PatientConsents");

        migrationBuilder.DropTable(
            name: "RecordChanges");
    }
}

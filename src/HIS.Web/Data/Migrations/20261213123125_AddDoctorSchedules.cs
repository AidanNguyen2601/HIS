using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213123125_AddDoctorSchedules : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DoctorId",
            table: "Appointments",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "DoctorSchedules",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                DoctorId = table.Column<int>(type: "integer", nullable: false),
                RoomId = table.Column<int>(type: "integer", nullable: false),
                Weekday = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorSchedules", x => x.Id);
                table.ForeignKey(
                    name: "FK_DoctorSchedules_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DoctorSchedules_Users_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_DoctorId",
            table: "Appointments",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_DoctorSchedules_DoctorId_Weekday",
            table: "DoctorSchedules",
            columns: new[] { "DoctorId", "Weekday" });

        migrationBuilder.CreateIndex(
            name: "IX_DoctorSchedules_RoomId",
            table: "DoctorSchedules",
            column: "RoomId");

        migrationBuilder.AddForeignKey(
            name: "FK_Appointments_Users_DoctorId",
            table: "Appointments",
            column: "DoctorId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Appointments_Users_DoctorId",
            table: "Appointments");

        migrationBuilder.DropTable(
            name: "DoctorSchedules");

        migrationBuilder.DropIndex(
            name: "IX_Appointments_DoctorId",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "DoctorId",
            table: "Appointments");
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213054030_AddWaveThree : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "RemindedAt",
            table: "Appointments",
            type: "timestamp without time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ReminderAttempts",
            table: "Appointments",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "QueueTickets",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Date = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                Priority = table.Column<bool>(type: "boolean", nullable: false),
                AppointmentId = table.Column<int>(type: "integer", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CalledAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CalledById = table.Column<int>(type: "integer", nullable: true),
                Counter = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QueueTickets", x => x.Id);
                table.ForeignKey(
                    name: "FK_QueueTickets_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalTable: "Appointments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QueueTickets_Users_CalledById",
                    column: x => x.CalledById,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_QueueTickets_AppointmentId",
            table: "QueueTickets",
            column: "AppointmentId");

        migrationBuilder.CreateIndex(
            name: "IX_QueueTickets_CalledById",
            table: "QueueTickets",
            column: "CalledById");

        migrationBuilder.CreateIndex(
            name: "IX_QueueTickets_Date_Number",
            table: "QueueTickets",
            columns: new[] { "Date", "Number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "QueueTickets");

        migrationBuilder.DropColumn(
            name: "RemindedAt",
            table: "Appointments");

        migrationBuilder.DropColumn(
            name: "ReminderAttempts",
            table: "Appointments");
    }
}

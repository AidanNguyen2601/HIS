using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213094013_AddReportIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_Payments_PaidAt",
            table: "Payments",
            column: "PaidAt");

        migrationBuilder.CreateIndex(
            name: "IX_OrderItems_ResultAt",
            table: "OrderItems",
            column: "ResultAt");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_EndedAt",
            table: "Encounters",
            column: "EndedAt");

        migrationBuilder.CreateIndex(
            name: "IX_Encounters_SettledAt",
            table: "Encounters",
            column: "SettledAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Payments_PaidAt",
            table: "Payments");

        migrationBuilder.DropIndex(
            name: "IX_OrderItems_ResultAt",
            table: "OrderItems");

        migrationBuilder.DropIndex(
            name: "IX_Encounters_EndedAt",
            table: "Encounters");

        migrationBuilder.DropIndex(
            name: "IX_Encounters_SettledAt",
            table: "Encounters");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HIS.Web.Data.Migrations;

/// <inheritdoc />
public partial class _20261213021415_AddPatientNationality : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Nationality",
            table: "Patients",
            type: "character varying(3)",
            maxLength: 3,
            nullable: false,
            defaultValue: "000");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Nationality",
            table: "Patients");
    }
}

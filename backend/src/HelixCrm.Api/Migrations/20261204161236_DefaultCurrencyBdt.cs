using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelixCrm.Api.Migrations
{
    /// <inheritdoc />
    public partial class DefaultCurrencyBdt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                table: "Organizations",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "BDT",
                oldClrType: typeof(string),
                oldType: "text");

            // Workspaces previously defaulted to USD; the product default is now BDT.
            migrationBuilder.Sql("""UPDATE "Organizations" SET "Currency" = 'BDT' WHERE "Currency" = 'USD';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                table: "Organizations",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(8)",
                oldMaxLength: 8,
                oldDefaultValue: "BDT");
        }
    }
}

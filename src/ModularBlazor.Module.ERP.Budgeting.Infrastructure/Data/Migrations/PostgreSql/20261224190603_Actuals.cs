using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Actuals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "actual_balances",
                schema: "erp_budgeting",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Month = table.Column<int>(type: "integer", nullable: false),
                    Debit = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_actual_balances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "posted_entry_marks",
                schema: "erp_budgeting",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_posted_entry_marks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_actual_balances_TenantId",
                schema: "erp_budgeting",
                table: "actual_balances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_actual_balances_TenantId_CompanyCode_Year_Account_Month",
                schema: "erp_budgeting",
                table: "actual_balances",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Account", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_posted_entry_marks_TenantId",
                schema: "erp_budgeting",
                table: "posted_entry_marks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_posted_entry_marks_TenantId_CompanyCode_Number",
                schema: "erp_budgeting",
                table: "posted_entry_marks",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "actual_balances",
                schema: "erp_budgeting");

            migrationBuilder.DropTable(
                name: "posted_entry_marks",
                schema: "erp_budgeting");
        }
    }
}

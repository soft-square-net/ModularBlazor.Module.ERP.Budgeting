using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data.Migrations.SqlServer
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Debit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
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

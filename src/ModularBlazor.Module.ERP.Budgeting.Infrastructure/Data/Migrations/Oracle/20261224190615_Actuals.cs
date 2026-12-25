using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Actuals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_budgeting_actual_balances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Account = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Month = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Debit = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_budgeting_actual_balances", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_budgeting_posted_entry_marks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_budgeting_posted_entry_marks", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_budgeting_actual_balances_TenantId",
                table: "erp_budgeting_actual_balances",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_budgeting_actual_balances_TenantId_CompanyCode_Year_Account_Month",
                table: "erp_budgeting_actual_balances",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Account", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_budgeting_posted_entry_marks_TenantId",
                table: "erp_budgeting_posted_entry_marks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_budgeting_posted_entry_marks_TenantId_CompanyCode_Number",
                table: "erp_budgeting_posted_entry_marks",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_budgeting_actual_balances");

            migrationBuilder.DropTable(
                name: "erp_budgeting_posted_entry_marks");
        }
    }
}

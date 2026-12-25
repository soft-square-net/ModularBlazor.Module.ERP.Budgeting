using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Budgeting.Core;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class AccountCopyConfiguration : IEntityTypeConfiguration<AccountCopy>
{
    public void Configure(EntityTypeBuilder<AccountCopy> account)
    {
        account.ToTable("accounts");
        account.Property(a => a.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        account.Property(a => a.Code).HasMaxLength(Rules.AccountCodeMaxLength);
        account.Property(a => a.NameEn).HasMaxLength(Rules.NameMaxLength);
        account.Property(a => a.NameAr).HasMaxLength(Rules.NameMaxLength);
        account.Property(a => a.Type).HasMaxLength(20);
        account.Property(a => a.ParentCode).HasMaxLength(Rules.AccountCodeMaxLength);
        account.Ignore(a => a.CanBeBudgeted);
        account.HasIndex(a => new { a.TenantId, a.CompanyCode, a.Code }).IsUnique();
    }
}

public sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> budget)
    {
        budget.ToTable("budgets");
        budget.Property(b => b.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        budget.Property(b => b.Name).HasMaxLength(Rules.BudgetNameMaxLength);
        budget.Property(b => b.Currency).HasMaxLength(3);
        budget.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        budget.Property(b => b.CreatedBy).HasMaxLength(100);
        budget.Property(b => b.SubmittedBy).HasMaxLength(100);
        budget.Property(b => b.DecidedBy).HasMaxLength(100);
        budget.Property(b => b.RejectedReason).HasMaxLength(Rules.ReasonMaxLength);
        budget.Property(b => b.CopiedFrom).HasMaxLength(Rules.BudgetNameMaxLength + 10);
        budget.Property(b => b.Version).IsConcurrencyToken();
        budget.Ignore(b => b.Total).Ignore(b => b.Rows);
        budget.HasIndex(b => new { b.TenantId, b.CompanyCode, b.Year, b.Name }).IsUnique();
        budget.HasIndex(b => new { b.TenantId, b.CompanyCode, b.Status });
        budget.OwnsMany(b => b.Lines, line =>
        {
            line.ToTable("budget_lines");
            line.WithOwner().HasForeignKey("BudgetId");
            line.HasKey(l => l.Id);
            line.Property(l => l.AccountCode).HasMaxLength(Rules.AccountCodeMaxLength);
            line.Property(l => l.Amount).HasPrecision(18, 2);
            line.HasIndex("BudgetId", nameof(BudgetLine.AccountCode), nameof(BudgetLine.Month)).IsUnique();
        });
        budget.Navigation(b => b.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class ActualBalanceConfiguration : IEntityTypeConfiguration<ActualBalance>
{
    public void Configure(EntityTypeBuilder<ActualBalance> balance)
    {
        balance.ToTable("actual_balances");
        balance.Property(b => b.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        balance.Property(b => b.Account).HasMaxLength(Rules.AccountCodeMaxLength);
        balance.Property(b => b.Debit).HasPrecision(18, 4);
        balance.Property(b => b.Credit).HasPrecision(18, 4);
        balance.HasIndex(b => new { b.TenantId, b.CompanyCode, b.Year, b.Account, b.Month }).IsUnique();
    }
}

public sealed class PostedEntryMarkConfiguration : IEntityTypeConfiguration<PostedEntryMark>
{
    public void Configure(EntityTypeBuilder<PostedEntryMark> mark)
    {
        mark.ToTable("posted_entry_marks");
        mark.Property(m => m.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        mark.Property(m => m.Number).HasMaxLength(50);
        mark.HasIndex(m => new { m.TenantId, m.CompanyCode, m.Number }).IsUnique();
    }
}

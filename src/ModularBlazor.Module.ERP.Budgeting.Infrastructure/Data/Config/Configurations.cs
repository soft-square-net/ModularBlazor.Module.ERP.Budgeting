using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Budgeting.Core;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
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

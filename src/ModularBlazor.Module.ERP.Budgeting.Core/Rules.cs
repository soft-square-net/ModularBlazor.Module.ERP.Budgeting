namespace ModularBlazor.Module.ERP.Budgeting.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;

    /// <summary>Finance's account codes: English letters, digits, dots and hyphens, at most 20.</summary>
    public const int AccountCodeMaxLength = 20;
    public const int BudgetNameMaxLength = 50;
    public const int ReasonMaxLength = 500;

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }

    /// <summary>A Finance account code: English letters, digits, dots and hyphens, upper case, at most 20.</summary>
    public static string AccountCode(string? code)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= AccountCodeMaxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.')
            ? text
            : throw new DomainException($"'{code}' is not an account code: 1 to {AccountCodeMaxLength} English digits, letters, dots or hyphens.");
    }

    /// <summary>The budget's year.</summary>
    public static int Year(int year) =>
        year is >= 2000 and <= 2100 ? year : throw new DomainException("The year is between 2000 and 2100.");

    /// <summary>A budget's name (its version: Original, Revised ...): needed, at most 50 characters.</summary>
    public static string BudgetName(string? name) =>
        Text(name, BudgetNameMaxLength, "budget name") ?? throw new DomainException("A budget has a name, such as Original or Revised.");

    /// <summary>An amount of money: not negative, at most two decimals, below a trillion.</summary>
    public static decimal Money(decimal amount, string what) =>
        amount >= 0 && amount < 1_000_000_000_000m && amount == decimal.Round(amount, 2)
            ? amount
            : throw new DomainException($"The {what} is an amount with at most two decimals, not negative.");
}

using System.Globalization;

namespace ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

/// <summary>
/// Reads budget rows pasted from a spreadsheet: one account per line, cells separated by tabs. A line has the account code and twelve month amounts (January first), or the
/// code and one yearly amount, which is spread over the twelve months (the last month takes the rounding). A first line that has a code but no number in its second cell is a
/// heading and skipped. Amounts may carry spaces and thousands commas; a cell left empty is zero.
/// </summary>
public static class BudgetPaste
{
    public static IReadOnlyList<BudgetRowDetails> Parse(string? text)
    {
        var rows = new List<BudgetRowDetails>();
        var lines = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var number = 0;
        foreach (var raw in lines)
        {
            number++;
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var cells = raw.Split('\t');
            var code = Rules.AccountCode(cells[0]);
            if (cells.Length < 2) throw new DomainException($"Line {number}: after the account code come twelve months, or one amount for the year.");
            if (rows.Count == 0 && number == 1 && !TryAmount(cells[1], out _) && cells[1].Trim().Length > 0) continue; // a heading
            if (cells.Length == 2)
            {
                var year = Amount(cells[1], number);
                var each = decimal.Round(year / Budget.Months, 2, MidpointRounding.ToZero);
                var months = Enumerable.Repeat(each, Budget.Months).ToArray();
                months[^1] = year - each * (Budget.Months - 1);
                rows.Add(new BudgetRowDetails(code, months));
                continue;
            }
            if (cells.Length != Budget.Months + 1) throw new DomainException($"Line {number}: {code} has {cells.Length - 1} amounts; a line has twelve months, or one for the year.");
            rows.Add(new BudgetRowDetails(code, [.. cells.Skip(1).Select(c => Amount(c, number))]));
        }
        return rows;
    }

    private static decimal Amount(string cell, int line) =>
        TryAmount(cell, out var value) ? value : throw new DomainException($"Line {line}: '{cell.Trim()}' is not an amount.");

    private static bool TryAmount(string cell, out decimal value)
    {
        var text = new string([.. cell.Where(c => !char.IsWhiteSpace(c) && c != ',').Select(c => c is >= '\u0660' and <= '\u0669' ? (char)('0' + (c - '\u0660')) : c)]);
        if (text.Length == 0) { value = 0; return true; }
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }
}

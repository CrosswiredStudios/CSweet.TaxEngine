using System.Globalization;

namespace CSweet.TaxEngine;

public static partial class Rules
{
    private static string State(string row, Sheet main)
    {
        if (row.Length > 4096 || row.Split(' ', 5) is not ["CSWEET-STATE/1", var code, var scope, var mode, var payload])
            throw new InvalidDataException();
        Require(Jurisdictions.Contains(code) && code != "US");
        bool business = main.Kind == "1065";
        Require(business ? scope == "nexus" : scope is "resident" or "nonresident" or "part-year");
        var sheet = Parse(payload);
        decimal N(string name) => sheet.Cost(name);
        int count = sheet.Values.Count;
        Require(sheet.Kind == "STATE" && N("over") == Math.Max(0, N("paid") - N("tax")) &&
            N("due") == Math.Max(0, N("tax") - N("paid")));
        if (mode == "reviewed")
        {
            Require(count == 4 || count == 5 && N("basis") >= 0);
            return code;
        }
        var ca = Data.GetProperty("California");
        if (mode == "llc")
        {
            Require(code == "CA" && business && count == 7);
            decimal revenue = N("revenue"), fee = 0;
            int i = 0;
            foreach (var threshold in ca.GetProperty("Floors").EnumerateArray())
            {
                if (revenue >= threshold.GetDecimal()) fee = ca.GetProperty("Fees")[i].GetDecimal();
                i++;
            }
            Require(revenue == Round(revenue, 0) && N("fee") == fee && N("annual") == Limit("California", "AnnualTax")
                && N("tax") == fee + N("annual"));
            return code;
        }
        bool california = code == "CA";
        Require(!business && scope == "resident" && mode == (california ? "california" : "resident") &&
            count == (california ? 14 : 12) &&
            sheet.Get("federal") == (california ? Round(main.Get("11b"), 0) : main.Get("11b")) &&
            N("agi") == sheet.Get("federal") - N("sub") + N("add") &&
            N("basis") == Math.Max(0, N("agi") - N("deduction")) && N("credits") >= 0 && N("other") >= 0);
        if (california)
        {
            Require(N("regular") == CaliforniaTax(main.Get("status"), N("basis")) &&
                N("health") == Round(Math.Max(0, N("basis") - Limit("California", "HealthThreshold")) * Limit("California", "HealthRate"), 0) &&
                N("tax") == Math.Max(0, N("regular") - N("credits")) + N("health") + N("other"));
        }
        return code;
    }

    private static readonly Lazy<decimal[][]> Table = new(() =>
    {
        var text = Resource("California2026.csv");
        Require(Digest(text) == Data.GetProperty("California").GetProperty("TableSha256").GetString());
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Split(',').Select(x => decimal.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToArray();
    });

    private static decimal CaliforniaTax(decimal status, decimal basis)
    {
        Require(basis == Round(basis, 0));
        var (name, col) = status switch { 2 or 5 => ("Joint", 2), 4 => ("Head", 3), _ => ("Default", 1) };
        if (basis <= 100000) return Table.Value[((int)basis + 49) / 100][col];
        var schedule = Data.GetProperty("Resident").GetProperty("CA").GetProperty(name);
        var edges = schedule.GetProperty("Edges");
        int band = edges.EnumerateArray().Count(x => basis > x.GetDecimal());
        decimal floor = band == 0 ? 0 : edges[band - 1].GetDecimal();
        var fixedTax = Data.GetProperty("California").GetProperty("FixedTax")[col - 1][band].GetDecimal();
        return Round(fixedTax + Round((basis - floor) * schedule.GetProperty("Rates")[band].GetDecimal() / 100), 0);
    }
}

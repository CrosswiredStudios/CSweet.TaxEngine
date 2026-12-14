using System.Globalization;

namespace CSweet.TaxEngine;

// This flow verifies the supported numeric schedules, not identity, eligibility,
// source documents or signatures. Those stay outside the simulator.
internal sealed partial class DraftVerifier
{
    private void CheckSettlement(Sheet main, Sheet? family, Sheet? qbi, Sheet? extension, Sheet? income, Sheet[] jobs)
    {
        decimal N(string key) => main.Cost(key);
        Require(N("14") == N("12e") + N(layout.AdditionalDeduction) + main.Zero("13a") &&
            main.Has("13a") == (qbi != null) && N("21") == N("19"));
        if (qbi != null) CheckQualifiedIncome(main, qbi, jobs.Length > 0 && income?.Get("3") == 0);
        if (family != null) CheckChildren(main, family);
        if (N("27a") != 0) CheckEarnedCredit(main, income);
        Require(main.Has("31") == (extension != null));
        if (extension != null)
            Require(extension.Cost("10") > 0 && extension.Get("10") == extension.Get("15") && extension.Get("15") == N("31"));
        Require(N("25d") == N("25a") + N("25b") + N("25c") &&
            N("32") == N("27a") + N("28") + main.Zero("31") &&
            N("33") == N("25d") + N("26") + N("32") &&
            main.Zero("34") == Math.Max(0, N("33") - N("24")) &&
            main.Zero("37") == Math.Max(0, N("24") - N("33")));
    }

    private void CheckQualifiedIncome(Sheet main, Sheet qbi, bool whole)
    {
        decimal N(string key) => qbi.Get(key);
        decimal Component(decimal amount) => Round(amount * Limit("Qbi", "Rate"), whole ? 0 : 2);
        var businesses = qbi.Values.Where(item => item.Key.StartsWith('B')).ToArray();
        var before = main.Get("11b") - main.Get("12e") - main.Get(layout.AdditionalDeduction);
        Require(businesses.Length > 0 && Enumerable.Range(1, businesses.Length).All(i => qbi.Has("B" + i.ToString(CultureInfo.InvariantCulture))) &&
            N("2") == businesses.Sum(v => v.Value) && before >= 0 &&
            before <= Limit("Qbi", main.Get("status") == 2 ? "JointThreshold" : "Threshold"));
        decimal net = N("2") - qbi.Cost("3");
        Require(N("4") == Math.Max(0, net) && N("5") == Component(N("4")) &&
            N("6") == 0 && N("7") == 0 && N("8") == 0 && N("9") == 0 && N("10") == N("5") &&
            N("11") == before && N("12") == 0 && N("13") == before && N("14") == Component(before) &&
            N("15") == Math.Min(N("10"), N("14")) && N("15") == main.Cost("13a") &&
            N("16") == Math.Max(0, -net) && N("17") == 0);
    }

    private void CheckChildren(Sheet main, Sheet sheet)
    {
        decimal N(string key) => sheet.Cost(key);
        decimal F(string key) => Limit("Family", key);
        decimal threshold = F(main.Get("status") == 2 ? "JointThreshold" : "Threshold");
        decimal excess = decimal.Ceiling(Math.Max(0, sheet.Get("1") - threshold) / F("Step"));
        Require(N("2d") == 0 && sheet.Get("3") == sheet.Get("1") &&
            N("4") % 1 == 0 && N("6") % 1 == 0 && N("4") + N("6") is > 0 and <= 30 &&
            N("9") == threshold && N("10") == excess * F("Step") && N("11") == excess * F("Reduction") &&
            N("12") == Math.Max(0, N("8") - N("11")) && N("13") <= main.Cost("18") &&
            N("16a") == N("12") - N("14"));
        decimal remaining = Math.Min(N("16a"), F("Refundable") * N("4"));
        if (N("16a") > 0) Require(N("count") == N("4") && N("16b") == F("Refundable") * N("4"));
        else Require(!sheet.Has("count", "16b"));
        bool alternative = sheet.Has("21", "22", "23", "24", "25", "26");
        if (remaining == 0)
        {
            Require(!alternative && !sheet.Has("17", "18a", "19", "20", "27"));
            return;
        }
        decimal earned = Math.Max(0, N("18a") - F("EarnedFloor"));
        Require(N("17") == remaining && sheet.Zero("19") == earned && N("20") == Round(earned * F("EarnedRate")) &&
            alternative == (N("4") >= 3 && remaining > N("20")));
        if (alternative)
            Require(N("23") == N("21") + N("22") && N("25") == Math.Max(0, N("23") - N("24")) &&
                N("26") == Math.Max(N("25"), N("20")));
        Require(N("27") == Math.Min(remaining, alternative ? N("26") : N("20")));
    }

    // The number of EIC children is separately reviewed and absent from v1.
    // Reject amounts impossible for every column. Never infer eligibility from 8812.
    private void CheckEarnedCredit(Sheet main, Sheet? income)
    {
        bool joint = main.Get("status") == 2;
        var caps = Data.GetProperty("EarnedCredit").GetProperty(joint ? "Joint" : "Single");
        decimal wages = main.Cost("1a"), interest = main.Cost("2b");
        Require(income == null && wages >= 1 && interest <= Limit("Bank", "EicInvestmentLimit") &&
            (interest == 0 || wages >= Limit("Bank", "MinimumWages")));
        decimal Lookup(decimal amount, int column) => amount >= caps[column].GetDecimal() ? 0 :
            Earned[(int)(amount / 50)][(joint ? 4 : 0) + column];
        Require(Enumerable.Range(0, 4).Any(c => Math.Min(Lookup(wages, c), Lookup(wages + interest, c)) == main.Get("27a")));
    }

    private void CheckRentalLines(Sheet[] pages)
    {
        decimal rents = 0, interest = 0, depreciation = 0, costs = 0, gains = 0, losses = 0;
        int rentals = 0;
        foreach (var page in pages)
        {
            foreach (char column in "ABC")
            {
                if (!page.Values.Keys.Any(k => k.StartsWith(column))) continue;
                decimal N(string line) => page.Cost(column + line);
                decimal days = N("days") + N("use");
                Require(N("days") % 1 == 0 && N("use") % 1 == 0 && days <= (DateTime.IsLeapYear(layout.Year) ? 366 : 365));
                var expense = Enumerable.Range(5, 15).Sum(i =>
                {
                    string key = column + i.ToString(CultureInfo.InvariantCulture);
                    return page.Has(key) ? page.Cost(key) : 0;
                });
                Require(N("20") == expense && page.Get(column + "21") == N("3") - expense);
                decimal loss = page.Zero(column + "22");
                Require(loss >= 0);
                rents += N("3");
                interest += N("12");
                depreciation += N("18");
                costs += expense;
                gains += Math.Max(0, N("3") - expense);
                // Released prior losses can exceed this year's net loss.
                losses += loss;
                rentals++;
            }
        }
        var first = pages[0];
        if (rentals > 0)
            Require(first.Get("23a") == rents && first.Get("23c") == interest && first.Get("23d") == depreciation &&
                first.Get("23e") == costs && first.Get("24") == gains && first.Get("25") == losses &&
                first.Get("26") == gains - losses);
        else Require(!first.Has("23a", "23c", "23d", "23e", "24", "25", "26"));
        Require(first.Has("32") == pages.Any(p => p.Values.Keys.Any(k => k.StartsWith('P'))));
        Require(rentals > 0 || first.Has("32"));
    }
}

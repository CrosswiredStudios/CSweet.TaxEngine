namespace CSweet.TaxEngine;

internal sealed partial class DraftVerifier
{
    private void ReconcileAdditional(Sheet main, Sheet? income, Sheet? s2, Sheet? schedule,
        Sheet? medicare, Sheet? niit, Sheet[] jobs)
    {
        decimal agi = main.Get("11b");
        decimal status = main.Get("status");
        if (schedule != null)
        {
            if (schedule.Get("1") != agi || schedule.Get("3") != agi + schedule.Cost("2e") ||
                schedule.Zero("15") + schedule.Zero("27") + schedule.Zero("36") + schedule.Zero("43") != schedule.Cost("44") ||
                schedule.Get("44") != main.Get(layout.AdditionalDeduction)) throw new InvalidDataException();
            foreach (var (start, end) in new[] { ("9","15"), ("21","27"), ("30","36") })
            {
                if (!schedule.Has(start, end)) continue;
                int row = int.Parse(start, System.Globalization.CultureInfo.InvariantCulture);
                decimal At(int delta) => schedule.Get((row + delta).ToString(System.Globalization.CultureInfo.InvariantCulture));
                decimal threshold = (row == 30 ? Limit("Deductions", "VehicleThreshold") : Limit("Deductions", "WorkThreshold")) * (status == 2 ? 2 : 1);
                decimal cap = row switch { 9 => Limit("Deductions", "Tips"), 21 => (status == 2 ? 2 : 1) * Limit("Deductions", "Overtime"), _ => Limit("Deductions", "Vehicle") };
                if (At(0) != Math.Min(At(-1), cap) || At(1) != schedule.Get("3") || At(2) != threshold ||
                    At(3) != Math.Max(0, At(1) - threshold) ||
                    At(4) != (row == 30 ? decimal.Ceiling(At(3) / Limit("Deductions", "Step")) : decimal.Floor(At(3) / Limit("Deductions", "Step"))) ||
                    At(5) != At(4) * (row == 30 ? Limit("Deductions", "VehicleReduction") : Limit("Deductions", "WorkReduction")) || At(6) != Math.Max(0, At(0) - At(5))) throw new InvalidDataException();
            }
            if (schedule.Has("37", "43") && (schedule.Get("37") != schedule.Get("3") ||
                schedule.Get("38") != (status == 2 ? 2 : 1) * Limit("Deductions", "SeniorThreshold") ||
                schedule.Get("39") != Math.Max(0, schedule.Get("37") - schedule.Get("38")) ||
                schedule.Get("40") != Round(schedule.Get("39") * Limit("Deductions", "SeniorRate")) ||
                schedule.Get("41") != Math.Max(0, Limit("Deductions", "Senior") - schedule.Get("40")) ||
                schedule.Cost("43") != 0 && schedule.Get("43") != schedule.Get("41") &&
                    (status != 2 || schedule.Get("43") != 2 * schedule.Get("41")))) throw new InvalidDataException();
        }
        else if (Settlement) Require(main.Get(layout.AdditionalDeduction) == 0);
        if (medicare != null)
        {
            decimal M(string key) => medicare.Cost(key);
            decimal limit = status == 2 ? Limit("Payroll", "JointThreshold") : Limit("Payroll", "Threshold");
            if (M("4") != M("1") + M("2") + M("3") || M("5") != limit || M("9") != limit || M("14") != limit ||
                M("6") != Math.Max(0, M("4") - limit) || M("7") != Round(M("6") * Limit("Payroll", "Additional")) ||
                M("10") != Math.Max(0, M("8") - limit) || M("11") != Round(M("10") * Limit("Payroll", "Additional")) ||
                M("12") != M("7") + M("11") || M("13") != jobs.Sum(j => j.Get("6")) ||
                M("15") != M("4") || M("16") != Math.Max(0, limit - M("15")) || M("17") != Math.Max(0, M("13") - M("16")) ||
                M("18") != Round(M("17") * Limit("Payroll", "Additional")) || M("20") != M("1") || M("21") != Round(M("20") * Limit("Payroll", "RegularWithholding")) ||
                M("22") != Math.Max(0, M("19") - M("21")) || M("24") != M("22") + M("23") ||
                M("24") > main.Zero("25c")) throw new InvalidDataException();
        }
        if (niit != null)
        {
            decimal N(string key) => niit.Get(key);
            if (N("1") != main.Get("2b") || N("4a") != (income?.Get("10") ?? 0) || N("4c") != N("4a") + N("4b") ||
                N("8") != N("1") + N("2") + N("3") + N("4c") + N("5d") + N("6") + N("7") ||
                N("9d") != niit.Cost("9a") + niit.Cost("9b") + niit.Cost("9c") || N("11") != N("9d") + N("10") ||
                N("12") != Math.Max(0, N("8") - N("11")) || N("13") != agi || N("14") != (status is 2 or 5 ? Limit("Payroll", "JointThreshold") : Limit("Payroll", "Threshold")) ||
                N("15") != Math.Max(0, agi - N("14")) || N("16") != Math.Min(N("12"), N("15")) ||
                N("17") != Round(N("16") * Limit("Payroll", "InvestmentRate"))) throw new InvalidDataException();
        }
        if (s2 == null)
        {
            if (medicare != null || niit != null) throw new InvalidDataException();
            return;
        }
        if (Settlement)
        {
            Require(s2.Cost("11") == (medicare?.Get("12") ?? 0) + (medicare?.Get("18") ?? 0) &&
                s2.Cost("12") == (niit?.Get("17") ?? 0) && s2.Cost("21") == s2.Cost("4") + s2.Get("11") + s2.Get("12"));
            return;
        }
        if (s2.Zero("6") != (niit?.Get("17") ?? 0) || s2.Zero("11") != (medicare?.Get("18") ?? 0) ||
            s2.Get("15") != s2.Get("4") + s2.Zero("6") + s2.Zero("11") ||
            s2.Zero("17b") != (medicare?.Get("12") ?? 0) || s2.Zero("17b") != s2.Zero("17d") ||
            s2.Zero("20") != s2.Zero("17d") || s2.Get("21") != s2.Get("15") + s2.Zero("20")) throw new InvalidDataException();
    }
}

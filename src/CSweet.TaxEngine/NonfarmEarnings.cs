namespace CSweet.TaxEngine;

internal sealed partial class DraftVerifier
{
    // Only the reviewed nonfarm partnership path may stop at 4c. Do not
    // default missing liability lines to zero on an incomplete full form.
    private Sheet[] TaxableSchedules(Sheet[] schedules, Sheet? income, Sheet[] rentals)
    {
        var stopped = schedules.Where(job => !job.Has("12", "13")).ToArray();
        if (stopped.Length == 0) return schedules;
        Require(layout.ShortScheduleSe == "signed-nonfarm-v1" && income?.Get("3") == 0 && rentals.Length == 1);
        foreach (var job in stopped)
        {
            var amount = job.Get("2");
            var adjusted = amount > 0 ? Round(amount * Limit("Payroll", "EarningsFactor"), 0) : amount;
            Require(job.Values.Count == 4 && Round(amount, 0) == amount && job.Get("3") == amount &&
                job.Get("4a") == adjusted && job.Get("4c") == adjusted && adjusted < Limit("Payroll", "Minimum"));
        }
        Require(MatchesMemberEarnings(schedules, rentals[0]));
        return schedules.Except(stopped).ToArray();
    }

    // The numeric projection omits aliases and recipients. Verify that a
    // disjoint allocation exists without assigning ownership. Four Schedule E
    // rows and two recipients bound this to at most 3^4 combinations.
    private static bool MatchesMemberEarnings(Sheet[] jobs, Sheet schedule)
    {
        var amounts = new List<decimal>();
        foreach (var prefix in new[] { "PA", "PB", "PC", "PD" })
        {
            if (!schedule.Has(prefix + "k", prefix + "i")) continue;
            decimal gain = schedule.Cost(prefix + "k"), loss = schedule.Cost(prefix + "i");
            if (gain == 0 && loss == 0) continue;
            if (gain > 0 && loss > 0 || schedule.Cost(prefix + "g") != 0 || schedule.Cost(prefix + "h") != 0 ||
                Round(gain - loss, 0) != gain - loss) return false;
            amounts.Add(gain - loss);
        }
        var targets = jobs.Select(j => j.Get("2")).ToArray();
        var lossesRequired = jobs.Select(j => !j.Has("12", "13")).ToArray();
        return Check(0, 0);

        bool Check(int index, int losses)
        {
            if (index == amounts.Count)
                return targets.All(n => n == 0) &&
                    !lossesRequired.Where((required, i) => required && (losses & (1 << i)) == 0).Any();
            if (Check(index + 1, losses)) return true; // reviewed zero box 14
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i] -= amounts[index];
                bool match = Check(index + 1, amounts[index] < 0 ? losses | (1 << i) : losses);
                targets[i] += amounts[index];
                if (match) return true;
            }
            return false;
        }
    }
}

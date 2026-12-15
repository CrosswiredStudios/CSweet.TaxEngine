namespace CSweet.TaxEngine;

internal sealed partial class DraftVerifier
{
    // Reconcile the numeric draft protocol independently of template rendering.
    private void Partnership(Sheet[] sheets)
    {
        Sheet? Find(string kind) => sheets.FirstOrDefault(x => x.Kind == kind);
        var entity = Find("1065") ?? throw new InvalidDataException();
        var members = sheets.Where(x => x.Kind == "K1").ToArray();
        if (members.Length < 2 || sheets.Length != members.Length + 1 ||
            entity.Get("1a") - entity.Get("1b") != entity.Get("1c") ||
            entity.Get("1c") - entity.Get("2") != entity.Get("3") ||
            entity.Get("3") + entity.Get("7") != entity.Get("8") ||
            entity.Get("8") - entity.Get("22") != entity.Get("23") ||
            entity.Get("23") != entity.Get("K1") || entity.Get("10") != entity.Get("K4c") ||
            members.Sum(m => m.Get("1")) != entity.Get("23") || members.Sum(m => m.Get("4c")) != entity.Get("10"))
            throw new InvalidDataException();
        string[] costs = ["9", "11", "12", "13", "14", "15", "17", "18", "19", "20", "21"];
        if (Settlement)
        {
            // Match the supported whole-dollar ordinary-income or loss worksheet.
            var services = entity.Cost("10");
            Require(entity.Cost("1a") > entity.Cost("1b") && entity.Get("23") != 0 &&
                entity.Get("2") == 0 && entity.Get("7") == 0 && (services == 0 || entity.Get("23") > 0) &&
                entity.Get("16c") == 0 && entity.Get("20") == 0 &&
                entity.Get("K4a") == services && entity.Get("K4b") == 0 &&
                entity.Values.Values.All(value => value == Round(value, 0)) &&
                members.All(member => Math.Sign(member.Get("1")) == Math.Sign(entity.Get("23")) &&
                    member.Get("1") == Round(member.Get("1"), 0) && member.Get("4b") == 0 &&
                    member.Cost("4a") == Round(member.Get("4a"), 0)));
        }
        if (entity.Has(costs) && costs.Sum(entity.Cost) + entity.Cost("10") + entity.Cost("16c") != entity.Get("22"))
            throw new InvalidDataException();
        foreach (var member in members)
        {
            if (member.Has("4a", "4b") && member.Cost("4a") + member.Cost("4b") != member.Get("4c"))
                throw new InvalidDataException();
            if (member.Has("L1", "L2", "L3", "L4", "L5", "L6") &&
                member.Get("L1") + member.Cost("L2") + member.Get("L3") + member.Get("L4") - member.Cost("L5") != member.Get("L6"))
                throw new InvalidDataException();
        }
        if (entity.Has("K4a", "K4b") &&
            (entity.Cost("K4a") + entity.Cost("K4b") != entity.Get("K4c") ||
             members.Sum(m => m.Zero("4a")) != entity.Get("K4a") ||
             members.Sum(m => m.Zero("4b")) != entity.Get("K4b"))) throw new InvalidDataException();
        Require(entity.Cost("22") >= entity.Cost("10") + entity.Cost("16c"));
    }

    private void Personal(Sheet[] sheets)
    {
        Sheet? Find(string kind) => sheets.FirstOrDefault(x => x.Kind == kind);
        var main = Find("1040") ?? throw new InvalidDataException();
        var family = Find("8812");
        var income = Find("S1");
        var rentals = sheets.Where(x => x.Kind == "E").ToArray();
        var schedules = sheets.Where(x => x.Kind is "SE-primary" or "SE-spouse").ToArray();
        var jobs = TaxableSchedules(schedules, income, rentals);
        if (sheets.Any(x => x.Kind is not ("1040" or "8812" or "S1" or "S2" or "E" or "SE-primary" or "SE-spouse" or "8959" or "8960" or "S1A") &&
                !(Settlement && x.Kind is "8995" or "S3")) ||
            main.Get("status") is not (1 or 2 or 4 or 5) || main.Get("status") != 2 && Find("SE-spouse") != null ||
            main.Get("1a") != main.Get("1z") || main.Get("9") - main.Get("10") != main.Get("11a") ||
            main.Get("11a") != main.Get("11b") || Math.Max(0, main.Get("11b") - main.Get("14")) != main.Get("15") ||
            main.Get("16") != main.Get("18") || Math.Max(0, main.Get("18") - main.Get("21")) != main.Get("22") ||
            main.Get("22") + main.Get("23") != main.Get(Settlement ? "24" : "24a") ||
            !Settlement && main.Get("24c") != main.Get("24a") ||
            main.Get("19") != (family?.Get("14") ?? 0) || main.Get("28") != (family?.Zero("27") ?? 0) ||
            family != null && family.Get("1") != main.Get("11b") ||
            main.Get("10") != (income?.Get("26") ?? 0) ||
            jobs.Sum(x => x.Get("13")) != (income?.Get("15") ?? 0) ||
            (Find("S2")?.Get("21") ?? 0) != main.Get("23") ||
            (Find("S2")?.Get("4") ?? 0) != jobs.Sum(x => x.Get("12"))) throw new InvalidDataException();
        CheckIncome(main, income, family, jobs);
        ReconcileAdditional(main, income, Find("S2"), Find("S1A"), Find("8959"), Find("8960"), jobs);
        if (Settlement)
            CheckSettlement(main, family, Find("8995"), Find("S3"), income, schedules);
        else
            CheckEstimate(main);
        CheckScheduleE(main, income, rentals);
    }

    private static void CheckEstimate(Sheet main)
    {
        if (main.Has("25b", "25c", "25d", "26"))
        {
            decimal payments = main.Cost("25d") + main.Cost("26");
            if (main.Cost("25a") + main.Cost("25b") + main.Cost("25c") != main.Get("25d") ||
                main.Get("28") == 0 && payments != main.Get("33")) throw new InvalidDataException();
        }
        if (main.Get("28") > 0)
        {
            if (main.Values.Keys.Any(k => k is "33" or "34" or "37")) throw new InvalidDataException();
        }
        else if (main.Get("33") - main.Get("24c") != main.Zero("34") - main.Zero("37")) throw new InvalidDataException();
    }

    private void CheckScheduleE(Sheet main, Sheet? income, Sheet[] rentals)
    {
        if (Settlement && rentals.Length > 0) CheckRentalLines(rentals);
        var first = rentals.FirstOrDefault();
        decimal net = rentals.Sum(x => "ABC".Sum(c => Math.Max(0, x.Zero(c + "21")) - x.Zero(c + "22")));
        if (net != (first?.Zero("26") ?? 0) ||
            rentals.Skip(1).Any(s => s.Values.Keys.Any(k => k.Length == 0 || k[0] is not ('A' or 'B' or 'C' or 'P'))) ||
            net + (first?.Zero("32") ?? 0) != (income?.Get("5") ?? 0) ||
            first?.Values.ContainsKey("32") == true && first.Get("41") != income?.Get("5")) throw new InvalidDataException();
        if (first != null && rentals.Any(r => r.Values.Keys.Any(k => k.StartsWith('P') || k.StartsWith("29") || k is "30" or "31")))
        {
            decimal g = 0, h = 0, i = 0, k = 0;
            foreach (var page in rentals)
                foreach (var row in new[] { "PA", "PB", "PC", "PD" })
                    if (page.Has(row + "g", row + "h", row + "i", row + "k"))
                    {
                        g += page.Cost(row + "g");
                        h += page.Cost(row + "h");
                        i += page.Cost(row + "i");
                        k += page.Cost(row + "k");
                    }
            if (g != first.Get("29bg") || h != first.Get("29ah") || i != first.Get("29bi") || k != first.Get("29ak") ||
                h + k != first.Get("30") || g + i != first.Get("31") || h + k - g - i != first.Get("32")) throw new InvalidDataException();
        }
        if (!main.Values.TryGetValue("8", out var more) ||
            (more != (income?.Get("10") ?? 0) || main.Get("1z") + main.Get("2b") + more != main.Get("9"))) throw new InvalidDataException();
    }


    private decimal Limit(string section, string field) => Data.GetProperty(section).GetProperty(field).GetDecimal();

    private void CheckIncome(Sheet main, Sheet? income, Sheet? family, Sheet[] jobs)
    {
        var status = main.Get("status") switch
        {
            1 => "single", 2 or 5 => "joint", 4 => "head of household", _ => throw new InvalidDataException()
        };
        decimal basis = main.Cost("15");
        if (Settlement && basis < Federal[^1][0])
        {
            int column = status switch { "single" => 1, "joint" => 2, _ => 4 };
            Require(Federal.First(row => basis < row[0])[column] == main.Get("16"));
        }
        else
            Require(ScheduleTax(status, basis) == main.Get("16"));

        var gift = Settlement ? 0 : main.Cost("12f");
        Require(main.Cost("14") >= main.Cost("12e") + gift + main.Cost(layout.AdditionalDeduction) &&
            main.Cost("21") >= main.Cost("19") &&
            main.Zero("34") >= 0 && main.Zero("37") >= 0 && !(main.Has("34") && main.Has("37")));
        if (income != null)
            Require(income.Get("10") == income.Get("3") + income.Get("5") && income.Cost("26") >= income.Cost("15"));
        if (family != null)
        {
            Require(family.Cost("5") == family.Cost("4") * Limit("Family", "Child") &&
                family.Cost("7") == family.Cost("6") * Limit("Family", "Other") &&
                family.Get("8") == family.Get("5") + family.Get("7") &&
                family.Get("14") == Math.Min(family.Cost("12"), family.Cost("13")));
        }
        foreach (var job in jobs)
        {
            decimal Money(decimal n) => Round(n, Settlement && income?.Zero("3") == 0 ? 0 : 2);
            if (Settlement)
                Require(job.Cost("2") == job.Get("3") && job.Get("4a") == Money(job.Get("3") * Limit("Payroll", "EarningsFactor")) &&
                    job.Get("4a") == job.Get("4c") && job.Get("4c") == job.Get("6") && job.Get("6") >= Limit("Payroll", "Minimum"));
            Require(job.Get("12") == job.Cost("10") + job.Cost("11") &&
                job.Get("13") == Money(job.Get("12") / 2) &&
                job.Cost("9") == Math.Max(0, Limit("Payroll", "WageCap") - job.Cost("8d")) &&
                job.Get("10") == Money(Math.Min(job.Get("9"), job.Cost("6")) * Limit("Payroll", "Social")) &&
                job.Get("11") == Money(job.Get("6") * Limit("Payroll", "Medicare")));
        }
    }

    private decimal ScheduleTax(string status, decimal basis)
    {
        decimal taxable = Settlement ? basis : basis switch
        {
            < 5 => 0, < 15 => 10, < 25 => 20,
            < 3000 => decimal.Floor(basis / 25) * 25 + 12.5m,
            < 100000 => decimal.Floor(basis / 50) * 50 + 25,
            _ => basis
        };
        var edges = Data.GetProperty("Federal").GetProperty(status).GetProperty("Edges");
        decimal regular = 0, floor = 0;
        int band = 0;
        foreach (var rate in Data.GetProperty("Rates").EnumerateArray())
        {
            decimal top = band < edges.GetArrayLength() ? Math.Min(taxable, edges[band++].GetDecimal()) : taxable;
            regular += (top - floor) * rate.GetDecimal() / 100;
            if (top == taxable) break;
            floor = top;
        }
        return Round(regular, !Settlement && basis < 100000 ? 0 : 2);
    }
}

using CSweet.TaxEngine;
using CSweet.TaxFiling.Contracts;

public class SettlementTests
{
    private const string Wages = "1040 status=2 1a=60000 1z=60000 2b=0 8=0 9=60000 10=0 11a=60000 11b=60000 12e=31500 13b=0 14=31500 15=28500 16=2946 18=2946 19=0 21=0 22=2946 23=0 24=2946 25a=6000 25b=0 25c=0 25d=6000 26=0 28=0 27a=0 32=0 33=6000 34=3054";
    private const string State = "CSWEET-STATE/1 CA resident california STATE federal=60000 sub=0 add=0 agi=60000 deduction=11412 basis=48588 regular=750 credits=306 health=0 other=0 tax=444 paid=1800 over=1356 due=0 wages=60000 withheld=1800 dependents=0 taxpayers=2";
    private static readonly ReviewEdition Edition = Rules.Editions.Single(x => x.Year == 2025);
    private static readonly ReviewPacket Packet = new(2025, Edition.Hash, [Wages], State);

    [Fact]
    public void RejectsCrossYearPacketsAndBalancedButFalseRefunds()
    {
        Assert.True(Rules.Check(Packet).Joint);
        Assert.True(Rules.Supports(2025, Edition.Hash));
        Assert.False(Rules.Supports(2026, Edition.Hash));
        Assert.False(Rules.Supports(2024, Edition.Hash));
        Assert.True(Rules.SupportsJurisdiction(2025, "US"));
        Assert.True(Rules.SupportsJurisdiction(2025, "CA"));
        Assert.False(Rules.SupportsJurisdiction(2025, "NV"));
        Assert.True(Rules.SupportsJurisdiction(2026, "NV"));
        foreach (var bad in new[] { Packet with { Year = 2026 }, Packet with { Edition = Rules.Hash },
            Packet with { Year = 2026, Edition = Rules.Hash }, Packet with { Federal = [Wages + " 24a=2946"] },
            Packet with { Federal = [Wages.Replace("2946", "2945").Replace("3054", "3055")] },
            Packet with { Federal = [Wages.Replace("27a=0 32=0 33=6000 34=3054", "27a=6500 32=6500 33=12500 34=9554")] },
            Packet with { Federal = [Wages.Replace("32=0 33=6000 34=3054", "31=2 32=2 33=6002 34=3056")] },
            Packet with { State = State.Replace("credits=306", "credits=307").Replace("444", "443").Replace("1356", "1357") },
            Packet with { State = State.Replace("CA ", "NV ") }, Packet with { State = State.Replace("withheld=1800", "withheld=1700") },
            Packet with { State = "CSWEET-STATE/1 CA resident reviewed STATE tax=0 paid=0 over=0 due=0" } })
            Assert.Throws<InvalidDataException>(() => Rules.Check(bad));
    }

    [Fact]
    public void ChecksSignedSchedulesBeforeExcludingThemFromTaxAndMedicare()
    {
        const string income = "S1 3=0 5=0 10=0 15=0 26=0";
        const string activity = "E PAg=0 PAh=0 PAi=8000 PAk=0 PBg=0 PBh=0 PBi=0 PBk=8000 32=0 41=0 29ah=0 29ak=8000 29bg=0 29bi=8000 30=8000 31=8000";
        const string cancel = "SE-primary 2=0 3=0 4a=0 4c=0";
        const string loss = "SE-spouse 2=-8000 3=-8000 4a=-8000 4c=-8000";
        ReviewPacket Make(params string[] jobs) => Packet with { Federal = [Wages, income, activity, ..jobs] };
        Assert.True(Rules.Check(Make(cancel)).Joint);
        Assert.True(Rules.Check(Make(loss)).Joint);
        foreach (var bad in new[] { Make(loss.Replace("4c=-8000", "4c=-7388")),
                Make(loss.Replace("-8000", "-7900")), Make(loss + " 6=0"), Make(loss + " 12=0"),
                Make(loss.Replace(" 4a=-8000", "")), Make(loss, cancel),
                Make("SE-primary 2=8000 3=8000 4a=7388 4c=7388"),
                Make("SE-primary 2=433 3=433 4a=400 4c=400"),
                Packet with { Federal = [Wages, income, cancel] } })
            Assert.Throws<InvalidDataException>(() => Rules.Check(bad));
    }

    [Fact]
    public void BindsHeaderMarkerFooterAndNumericProjection()
    {
        var reply = $"""
            # 2025 form drafts · personal 2025
            Tax rules · 2025 revision {Edition.Revision} · {Edition.Hash}
            CA-W2/1 local-private-fixture
            ```text
            CSWEET-2025/1
            {Wages}
            END
            ```
            ## State worksheet · CA
            {State}
            End of review · personal 2025 · 1 state worksheets
            """;
        Assert.Equal(Rules.Check(Packet), Rules.Check(DraftReader.Project(reply, "CA")));
        Assert.Null(DraftReader.Project(reply, "US").State);
        foreach (var change in new[] { reply.Replace("# 2025", "# 2026"), reply.Replace(Edition.Hash, Rules.Hash),
            reply.Replace("personal 2025", "personal 2026"), reply.Replace("CSWEET-2025", "CSWEET-2026"),
            reply.Replace("CA-W2/1", "CSWEET-2026/1"), reply.Replace(Wages, Wages + " name=1"),
            reply.Replace(State, State + "\n" + State), reply.Replace(State, State.Replace("CA ", "NV ")) })
            Assert.Throws<InvalidDataException>(() => DraftReader.Project(change, "CA"));
    }

    [Fact]
    public void PartnershipRevenueAndAllocationsMustReachTheCorrectStateReturn()
    {
        const string entity = "1065 1a=30000 1b=0 1c=30000 2=0 3=30000 7=0 8=30000 10=0 16c=0 22=10000 23=20000 K1=20000 K4c=0 9=0 11=0 12=0 13=10000 14=0 15=0 17=0 18=0 19=0 20=0 21=0 K4a=0 K4b=0";
        const string first = "K1 1=12000 4c=0 4a=0 4b=0", second = "K1 1=8000 4c=0 4a=0 4b=0";
        const string state = "CSWEET-STATE/1 CA nexus llc STATE revenue=30000 annual=800 fee=0 tax=800 paid=800 over=0 due=0";
        var packet = Packet with { Federal = [entity, first, second], State = state };
        Assert.Equal("1065", Rules.Check(packet).Form);
        Assert.Throws<InvalidDataException>(() => Rules.Check(packet with { State = state.Replace("30000", "29000") }));
        Assert.Throws<InvalidDataException>(() => Rules.Check(packet with { Federal = [entity, second, second] }));
        Assert.Throws<InvalidDataException>(() => Rules.Check(packet with { Federal = [entity.Replace(" 13=10000", ""), first, second] }));
    }

    [Fact]
    public void ServicePaymentsAndOtherDeductionsReconcileOnlyOnce()
    {
        const string entity = "1065 1a=30000 1b=0 1c=30000 2=0 3=30000 7=0 8=30000 10=3000 16c=0 22=10000 23=20000 K1=20000 K4c=3000 9=0 11=0 12=0 13=5000 14=1000 15=0 17=0 18=0 19=0 20=0 21=1000 K4a=3000 K4b=0";
        const string first = "K1 1=12000 4c=3000 4a=3000 4b=0", second = "K1 1=8000 4c=0 4a=0 4b=0";
        var packet = Packet with { Federal = [entity, first, second], State = null };
        Assert.Equal("1065", Rules.Check(packet).Form);
        foreach (var bad in new[]
        {
            packet with { Federal = [entity.Replace("21=1000", "21=1001"), first, second] },
            packet with { Federal = [entity, first.Replace("4a=3000", "4a=2000"), second] },
            packet with { Federal = [entity.Replace("K4a=3000 K4b=0", "K4a=0 K4b=3000"),
                first.Replace("4a=3000 4b=0", "4a=0 4b=3000"), second] },
            packet with { Federal = [entity, first.Replace("=3000", "=2999.50"), "K1 1=8000 4c=0.50 4a=0.50 4b=0"] },
            packet with { Federal = [entity.Replace("=30000", "=9000").Replace("=20000", "=-1000"),
                first.Replace("=12000", "=-600"), second.Replace("=8000", "=-400")] }
        })
            Assert.Throws<InvalidDataException>(() => Rules.Check(bad));
    }

    [Fact]
    public void ReconcileGenerated2025AgentPacketsWhenProvided()
    {
        if (Environment.GetEnvironmentVariable("CSWEET_TEST_PACKET_2025_DIR") is not { Length: > 0 } directory) return;
        var inputs = Directory.EnumerateFiles(directory, "forms-*25.txt")
            .Where(file => File.ReadAllText(file).Contains("CSWEET-2025/1")).ToArray();
        foreach (string required in new[] { "wages25", "family25", "north25", "south25", "ocr-bank25",
            "annual-north25", "annual-south25", "annual-household25", "service-north25",
            "workpay25", "tips25", "overtime25", "ocr-workpay25",
            "ocr-estimates25", "ocr-earnings25", "negative-llc25", "high-cents25", "loss-official25" })
            Assert.Contains(inputs, f => Path.GetFileName(f) == $"forms-{required}.txt");
        foreach (string path in inputs)
        {
            var reply = File.ReadAllText(path);
            try
            {
                var us = DraftReader.Project(reply, "US");
                var ca = DraftReader.Project(reply, "CA");
                Assert.Equal(2025, us.Year);
                Assert.Equal("CA", Rules.Check(ca).Jurisdiction);
                Assert.Equal(Rules.Check(us).FederalDigest, Rules.Check(ca).FederalDigest);
                Assert.DoesNotContain("CA-", System.Text.Json.JsonSerializer.Serialize(ca));
                if (us.Federal.Any(line => line.StartsWith("S1A ")))
                {
                    var omitted = us.Federal.Where(line => !line.StartsWith("S1A ")).ToArray();
                    Assert.Throws<InvalidDataException>(() => Rules.Check(ca with { Federal = omitted }));
                    var duplicate = us.Federal.Append(us.Federal.Single(line => line.StartsWith("S1A "))).ToArray();
                    Assert.Throws<InvalidDataException>(() => Rules.Check(us with { Federal = duplicate }));
                }
            }
            catch (InvalidDataException e) { throw new InvalidDataException(Path.GetFileName(path), e); }
        }
    }
}

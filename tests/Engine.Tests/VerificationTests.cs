using CSweet.TaxEngine;
using CSweet.TaxFiling.Contracts;

public class VerificationTests
{
    const string Wages = "1040 status=1 1a=50510 1z=50510 2b=0 8=0 9=50510 10=0 11a=50510 11b=50510 12e=16100 12f=0 13a=0 14=16100 15=34410 16=3883 18=3883 19=0 21=0 22=3883 23=0 24a=3883 24c=3883 25a=10268 25b=0 25c=0 25d=10268 26=0 28=0 33=10268 34=6385";
    static readonly ReviewPacket Packet = new(2026, Rules.Hash, [Wages], null);

    [Fact]
    public void BindsConsentToServiceAccountSubmissionCaseAndParent()
    {
        var d = Rules.Check(Packet);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var keys = new[] { d.Consent(a,a,a,a,null), d.Consent(b,a,a,a,null), d.Consent(a,b,a,a,null),
            d.Consent(a,a,b,a,null), d.Consent(a,a,a,b,null), d.Consent(a,a,a,a,b) };
        Assert.Equal(6, keys.Distinct().Count());
    }

    [Fact]
    public void RejectsUnknownYearsAmbiguousLinesAndBalancedButWrongIncomeTax()
    {
        foreach (var bad in new[] { Packet with { Year = 2027 }, Packet with { Edition = "old" },
            Packet with { Federal = [Wages + " 9=1"] }, Packet with { Federal = [Wages + " ssn=1"] },
            Packet with { Federal = [Wages.Replace("3883","3884").Replace("6385","6384")] },
            Packet with { Federal = [Wages, Wages] }, Packet with { Federal = [Wages.Replace("1a=50510","1a=50510.00")] },
            Packet with { State = "CSWEET-STATE/1 XX resident reviewed STATE tax=1 paid=1 due=0 over=0" } })
            Assert.Throws<InvalidDataException>(() => Rules.Check(bad));
    }

    [Fact]
    public void ReconcileAvailableAnnualHandoffFixtures()
    {
        if (Environment.GetEnvironmentVariable("CSWEET_TEST_PACKET_DIR") is not { Length: > 0 } path) return;
        foreach (var name in "household partnership additional family activities wage-lines member-lines split-lines llc resident surtaxes".Split(' '))
        {
            var reply = File.ReadAllText(Path.Combine(path, $"forms-{name}.txt"));
            var federal = DraftReader.Project(reply, "US");
            Assert.Equal("US", Rules.Check(federal).Jurisdiction);
            if (reply.Contains("CSWEET-STATE/1 CA"))
                Assert.Equal("CA", Rules.Check(DraftReader.Project(reply, "CA")).Jurisdiction);
        }
    }
}

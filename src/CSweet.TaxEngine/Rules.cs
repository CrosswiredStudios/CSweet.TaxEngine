using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CSweet.TaxFiling.Contracts;

namespace CSweet.TaxEngine;

public sealed record CheckedDraft(string Form, string Jurisdiction, bool Joint, string FederalDigest, string PacketDigest)
{
    // Bind consent to this service, authenticated account, unique submission,
    // business case, federal parent and all reviewed numeric lines.
    public string Consent(Guid instance, Guid account, Guid submission, Guid caseId, Guid? parent) =>
        Rules.Digest($"{Protocol.Version}|{instance:D}|{account:D}|{submission:D}|{caseId:D}|{parent:D}|{PacketDigest}");
}

public static partial class Rules
{
    public static IReadOnlyList<string> Jurisdictions { get; } = Array.AsReadOnly(
        "US AK AL AR AZ CA CO CT DC DE FL GA HI IA ID IL IN KS KY LA MA MD ME MI MN MO MS MT NC ND NE NH NJ NM NV NY OH OK OR PA RI SC SD TN TX UT VA VT WA WI WV WY".Split(' '));
    private static string Resource(string name)
    {
        using var reader = new StreamReader(typeof(Rules).Assembly.GetManifestResourceStream("CSweet.TaxEngine.Editions." + name)!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
    internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static readonly string Source = Resource("Rules2026.json");
    private static readonly JsonElement Data = JsonSerializer.Deserialize<JsonElement>(Source);
    private static readonly Dictionary<string, string[]> Allowed =
        JsonSerializer.Deserialize<Dictionary<string, string[]>>(Resource("Fields2026.json"))!;
    public static string Hash { get; } = Digest(Source);
    public static int Revision => Data.GetProperty("Revision").GetInt32();

    public static CheckedDraft Check(ReviewPacket packet)
    {
        Require(packet is { Year: 2026, Federal.Length: >= 1 and <= 33 } && packet.Edition == Hash &&
            Data.GetProperty("Stage").GetString() == "review" && Data.GetProperty("Year").GetInt32() == packet.Year);
        var forms = packet.Federal.Select(Parse).ToArray();
        foreach (var group in forms.GroupBy(x => x.Kind))
            Require(group.Count() <= (group.Key switch { "E" => 12, "K1" => 32, _ => 1 }));
        bool business = forms.Any(x => x.Kind == "1065");
        if (business) Partnership(forms);
        else Personal(forms);
        var main = forms.First(x => x.Kind == (business ? "1065" : "1040"));
        var code = packet.State == null ? "US" : State(packet.State, main);
        string federal = Digest($"2026|{Hash}|" + string.Join("\n", packet.Federal));
        return new(main.Kind, code, !business && main.Get("status") == 2, federal, Digest($"{federal}|{packet.State}"));
    }

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidDataException("The synthetic review packet is incomplete or inconsistent.");
    }
    private static decimal Round(decimal n, int digits = 2) => decimal.Round(n, digits, MidpointRounding.AwayFromZero);
    private sealed record Sheet(string Kind, Dictionary<string, decimal> Values)
    {
        public decimal Get(string key) => Values.TryGetValue(key, out var v) ? v : throw new InvalidDataException();
        public decimal Zero(string key) => Values.GetValueOrDefault(key);
        public bool Has(params string[] keys) => keys.Any(Values.ContainsKey);
        public decimal Cost(string key) => Get(key) >= 0 ? Get(key) : throw new InvalidDataException();
    }

    private static Sheet Parse(string line)
    {
        if (line == null || line.Length > 4096) throw new InvalidDataException();
        string[] parts = line.Split(' ');
        string form = parts[0] is "SE-primary" or "SE-spouse" ? "SE" : parts[0];
        if (parts.Length is < 2 or > 108 || !Allowed.TryGetValue(form, out var keys) || parts[0] == "SE")
            throw new InvalidDataException();
        var sheet = new Sheet(parts[0], []);
        foreach (var token in parts.Skip(1))
        {
            if (token.Split('=') is not [var key, var text] || !keys.Contains(key) || text.Length > 13 ||
                !decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal n) ||
                text != n.ToString("0.##", CultureInfo.InvariantCulture) || !sheet.Values.TryAdd(key, n))
                throw new InvalidDataException();
        }
        return sheet;
    }
}

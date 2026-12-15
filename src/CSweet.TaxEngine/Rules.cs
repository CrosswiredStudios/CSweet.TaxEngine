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

public sealed record ReviewEdition(int Year, int Revision, string Hash)
{
    public string Key => FormattableString.Invariant($"{Year}/{Hash}");
}

public static class Rules
{
    public static IReadOnlyList<string> Jurisdictions { get; } = Array.AsReadOnly(
        "US AK AL AR AZ CA CO CT DC DE FL GA HI IA ID IL IN KS KY LA MA MD ME MI MN MO MS MT NC ND NE NH NJ NM NV NY OH OK OR PA RI SC SD TN TX UT VA VT WA WI WV WY".Split(' '));

    private static readonly Dictionary<int, DraftVerifier> Verifiers = DraftVerifier.Load();
    public static IReadOnlyList<ReviewEdition> Editions { get; } = Array.AsReadOnly(
        Verifiers.Values.Select(v => v.Edition).OrderByDescending(v => v.Year).ToArray());

    // Retain the original 2026 API for existing clients. Select other years explicitly.
    public static string Hash => Verifiers[2026].Edition.Hash;
    public static int Revision => Verifiers[2026].Edition.Revision;
    public static bool Supports(int year, string edition) =>
        Verifiers.TryGetValue(year, out var verifier) && verifier.Edition.Hash == edition;

    public static bool SupportsJurisdiction(int year, string jurisdiction) =>
        Verifiers.TryGetValue(year, out var verifier) && verifier.Covers(jurisdiction);

    public static CheckedDraft Check(ReviewPacket packet) =>
        packet is { Federal.Length: >= 1 and <= 33 } && Verifiers.TryGetValue(packet.Year, out var verifier)
            && packet.Edition == verifier.Edition.Hash
                ? verifier.Verify(packet) : throw new InvalidDataException("Unsupported review packet.");

    internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

internal sealed partial class DraftVerifier
{
    private sealed record Layout(int Year, string Flow, string[] States, string AdditionalDeduction, string[] StateFields,
        string? ShortScheduleSe = null);
    private readonly Layout layout;
    private readonly JsonElement Data;
    private readonly Dictionary<string, string[]> Allowed;
    internal ReviewEdition Edition { get; }
    private bool Settlement => layout.Flow == "settlement";

    internal static Dictionary<int, DraftVerifier> Load() =>
        JsonSerializer.Deserialize<Layout[]>(Resource("Layouts.json"))!
            .ToDictionary(l => l.Year, l => new DraftVerifier(l));

    internal bool Covers(string code) =>
        Rules.Jurisdictions.Contains(code) && (code == "US" || layout.States.Contains("*") || layout.States.Contains(code));

    private DraftVerifier(Layout layout)
    {
        this.layout = layout;
        Require(layout.ShortScheduleSe == null || Settlement && layout.ShortScheduleSe == "signed-nonfarm-v1");
        var source = Annual("Rules", "json");
        Data = JsonSerializer.Deserialize<JsonElement>(source);
        Allowed = JsonSerializer.Deserialize<Dictionary<string, string[]>>(Annual("Fields", "json"))!;
        Require(layout.Flow is "settlement" or "estimate" && Data.GetProperty("Stage").GetString() == "review" &&
            Data.GetProperty("Schema").GetInt32() == 1 && Data.GetProperty("Year").GetInt32() == layout.Year &&
            layout.States.All(s => s == "*" || (s != "US" && Rules.Jurisdictions.Contains(s))) &&
            Allowed["1040"].Contains(layout.AdditionalDeduction) && layout.StateFields.All(Allowed["STATE"].Contains));
        Edition = new(layout.Year, Data.GetProperty("Revision").GetInt32(), Rules.Digest(source));
        California = Table("California", Data.GetProperty("California").GetProperty("TableSha256"), 4);
        if (Settlement)
        {
            Federal = Table("FederalTable", Data.GetProperty("FederalTableSha256"), 5);
            Earned = Table("EarnedCredit", Data.GetProperty("EarnedCredit").GetProperty("TableSha256"), 8);
        }
    }

    private readonly decimal[][] California;
    private readonly decimal[][] Federal = [];
    private readonly decimal[][] Earned = [];
    private decimal[][] Table(string name, JsonElement fingerprint, int columns)
    {
        var text = Annual(name, "csv");
        Require(Rules.Digest(text) == fingerprint.GetString());
        var rows = text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Split(',').Select(x => decimal.Parse(x, CultureInfo.InvariantCulture)).ToArray()).ToArray();
        Require(rows.Length > 0 && rows.All(row => row.Length == columns));
        return rows;
    }

    private string Annual(string name, string extension) =>
        Resource(FormattableString.Invariant($"{name}{layout.Year}.{extension}"));

    private static string Resource(string name)
    {
        using var reader = new StreamReader(typeof(Rules).Assembly.GetManifestResourceStream("CSweet.TaxEngine.Editions." + name)!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    internal CheckedDraft Verify(ReviewPacket packet)
    {
        var forms = packet.Federal.Select(Parse).ToArray();
        foreach (var group in forms.GroupBy(x => x.Kind))
            Require(group.Count() <= (group.Key switch { "E" => 12, "K1" => 32, _ => 1 }));
        bool business = forms.Any(x => x.Kind == "1065");
        if (business) Partnership(forms);
        else Personal(forms);
        var main = forms.First(x => x.Kind == (business ? "1065" : "1040"));
        var code = packet.State == null ? "US" : State(packet.State, main, forms.FirstOrDefault(x => x.Kind == "8812"));
        string federal = Rules.Digest(FormattableString.Invariant($"{Edition.Year}|{Edition.Hash}|") + string.Join("\n", packet.Federal));
        return new(main.Kind, code, !business && main.Get("status") == 2, federal, Rules.Digest($"{federal}|{packet.State}"));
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

    private Sheet Parse(string line)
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

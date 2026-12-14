using System.Globalization;
using CSweet.TaxFiling.Contracts;

namespace CSweet.TaxEngine;

// This projection runs on the taxpayer's device. Ignore chat text, property,
// business and partner aliases. Never forward the conversation or a PDF.
public static class DraftReader
{
    public static ReviewPacket Project(string answer, string jurisdiction)
    {
        if (answer.Length > 256_000) throw new InvalidDataException();
        var text = answer.ReplaceLineEndings("\n").TrimEnd();
        var lines = text.Split('\n');
        if (lines.Length < 7 || !lines[0].StartsWith("# 2026 form drafts · ", StringComparison.Ordinal) ||
            !text.EndsWith(" state worksheets", StringComparison.Ordinal)) throw new InvalidDataException();
        string label = lines[0]["# 2026 form drafts · ".Length..];
        int start = Array.IndexOf(lines, "CSWEET-2026/1"), end = Array.IndexOf(lines, "END");
        if (start < 2 || lines[start - 1] != "```text" || end <= start + 1 || end + 1 >= lines.Length ||
            lines[end + 1] != "```" || Array.LastIndexOf(lines, "CSWEET-2026/1") != start ||
            Array.LastIndexOf(lines, "END") != end) throw new InvalidDataException();
        var editions = lines[..start].Where(s => s.StartsWith("Tax rules · ", StringComparison.Ordinal)).ToArray();
        if (editions.Length != 1 || editions[0].Split(" · ") is not ["Tax rules", var year, var hash] ||
            year != FormattableString.Invariant($"2026 revision {Rules.Revision}") || hash != Rules.Hash)
            throw new InvalidDataException();
        string[] forms = lines[(start + 1)..end];
        bool business = forms.Any(f => f.StartsWith("1065 ", StringComparison.Ordinal));
        if (business ? label != "business 2026" && !label.StartsWith("business 2026 ", StringComparison.Ordinal)
            : label != "personal 2026") throw new InvalidDataException();
        HashSet<string> states = new();
        string? state = null;
        for (int i = end + 2; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith("## State worksheet · ", StringComparison.Ordinal)) continue;
            string code = lines[i]["## State worksheet · ".Length..];
            if (!states.Add(code) || !Rules.Jurisdictions.Contains(code) || code == "US") throw new InvalidDataException();
            if (code == jurisdiction && lines[i + 1].StartsWith("CSWEET-STATE/1 " + code + " ", StringComparison.Ordinal))
                state = lines[i + 1];
        }
        if (lines[^1] != $"End of review · {label} · {states.Count.ToString(CultureInfo.InvariantCulture)} state worksheets" ||
            jurisdiction != "US" && state == null) throw new InvalidDataException();
        var packet = new ReviewPacket(2026, hash, forms, state);
        if (Rules.Check(packet).Jurisdiction != jurisdiction) throw new InvalidDataException();
        return packet;
    }
}

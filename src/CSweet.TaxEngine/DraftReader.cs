using System.Globalization;
using CSweet.TaxFiling.Contracts;

namespace CSweet.TaxEngine;

// This projection runs on the taxpayer's device. Ignore chat text, property,
// business and partner aliases. Never forward the conversation or a PDF.
public static class DraftReader
{
    public static ReviewPacket Project(string answer, string jurisdiction)
    {
        if (answer is null || answer.Length > 256_000) throw new InvalidDataException();
        var text = answer.ReplaceLineEndings("\n").TrimEnd();
        var lines = text.Split('\n');
        var edition = Rules.Editions.SingleOrDefault(e =>
            lines[0].StartsWith(FormattableString.Invariant($"# {e.Year} form drafts · "), StringComparison.Ordinal));
        if (edition == null || lines.Length < 7 || !text.EndsWith(" state worksheets", StringComparison.Ordinal))
            throw new InvalidDataException();
        string period = edition.Year.ToString(CultureInfo.InvariantCulture);
        string label = lines[0][$"# {period} form drafts · ".Length..];
        string marker = $"CSWEET-{period}/1";
        int start = Array.IndexOf(lines, marker), end = Array.IndexOf(lines, "END");
        if (start < 2 || lines[start - 1] != "```text" || end <= start + 1 || end + 1 >= lines.Length ||
            lines[end + 1] != "```" || lines.Count(l => l.StartsWith("CSWEET-", StringComparison.Ordinal) &&
                !l.StartsWith("CSWEET-STATE/1 ", StringComparison.Ordinal)) != 1 ||
            Array.LastIndexOf(lines, "END") != end) throw new InvalidDataException();
        if (lines[..start].Any(l => l.StartsWith("CSWEET-STATE/", StringComparison.Ordinal))) throw new InvalidDataException();
        var editions = lines.Where(s => s.StartsWith("Tax rules · ", StringComparison.Ordinal)).ToArray();
        if (editions.Length != 1 || editions[0].Split(" · ") is not ["Tax rules", var year, var hash] ||
            year != FormattableString.Invariant($"{period} revision {edition.Revision}") || hash != edition.Hash)
            throw new InvalidDataException();
        string[] forms = lines[(start + 1)..end];
        bool business = forms.Any(f => f.StartsWith("1065 ", StringComparison.Ordinal));
        if (business ? label != $"business {period}" && !label.StartsWith($"business {period} ", StringComparison.Ordinal)
            : label != $"personal {period}") throw new InvalidDataException();
        HashSet<string> states = new();
        string? state = null;
        for (int i = end + 2; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("CSWEET-STATE/", StringComparison.Ordinal) ||
                i != lines.Length - 1 && lines[i].StartsWith("End of review · ", StringComparison.Ordinal))
                throw new InvalidDataException();
            if (!lines[i].StartsWith("## State worksheet · ", StringComparison.Ordinal)) continue;
            string code = lines[i]["## State worksheet · ".Length..];
            if (i + 1 >= lines.Length || !states.Add(code) || !Rules.Jurisdictions.Contains(code) || code == "US") throw new InvalidDataException();
            if (lines[i + 1].StartsWith("CSWEET-STATE/", StringComparison.Ordinal))
            {
                var row = lines[++i];
                if (!row.StartsWith("CSWEET-STATE/1 " + code + " ", StringComparison.Ordinal))
                    throw new InvalidDataException();
                if (code == jurisdiction) state = row;
            }
        }
        if (lines[^1] != $"End of review · {label} · {states.Count.ToString(CultureInfo.InvariantCulture)} state worksheets" ||
            jurisdiction != "US" && state == null) throw new InvalidDataException();
        var packet = new ReviewPacket(edition.Year, hash, forms, state);
        if (Rules.Check(packet).Jurisdiction != jurisdiction) throw new InvalidDataException();
        return packet;
    }
}

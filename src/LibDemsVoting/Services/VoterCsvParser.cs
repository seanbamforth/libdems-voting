using System.Net.Mail;
using System.Text;

namespace LibDemsVoting.Services;

public record ImportedVoter(string Name, string Email, string? MembershipNumber);

public record VoterCsvResult(List<ImportedVoter> Voters, List<string> Errors);

/// <summary>
/// Parses a CSV of voters. A header row is detected if any cell mentions "email";
/// recognised headers are Name / Full Name, First Name + Last Name (or Forename / Surname),
/// Email, and Membership Number. Without a header the columns are Name, Email, Membership Number.
/// </summary>
public static class VoterCsvParser
{
    public static VoterCsvResult Parse(string text)
    {
        var rows = ReadRows(text).Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        var voters = new List<ImportedVoter>();
        var errors = new List<string>();
        if (rows.Count == 0) return new(voters, ["The file is empty."]);

        int name = 0, email = 1, first = -1, last = -1, member = 2, start = 0;
        var header = rows[0].Select(Normalise).ToList();
        if (header.Any(h => h.Contains("email")))
        {
            start = 1;
            email = header.FindIndex(h => h.Contains("email"));
            name = header.FindIndex(h => h is "name" or "fullname" or "membername");
            first = header.FindIndex(h => h is "firstname" or "forename" or "givenname");
            last = header.FindIndex(h => h is "lastname" or "surname" or "familyname");
            member = header.FindIndex(h => h.Contains("member") && (h.Contains("number") || h.Contains("no") || h.Contains("id")));
            if (name < 0 && first < 0 && last < 0)
                errors.Add("No name column found (expected 'Name', or 'First Name' and 'Last Name'); names will be left blank.");
        }

        for (var i = start; i < rows.Count; i++)
        {
            var r = rows[i];
            string Cell(int idx) => idx >= 0 && idx < r.Count ? r[idx].Trim() : "";

            var fullName = name >= 0 ? Cell(name) : $"{Cell(first)} {Cell(last)}".Trim();
            var addr = Cell(email);
            if (!MailAddress.TryCreate(addr, out _))
            {
                errors.Add($"Line {i + 1}: '{addr}' is not a valid email address - skipped.");
                continue;
            }
            var memberNo = Cell(member);
            voters.Add(new ImportedVoter(fullName, addr, memberNo.Length > 0 ? memberNo : null));
        }
        return new(voters, errors);
    }

    private static string Normalise(string h) =>
        new string(h.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Minimal RFC 4180 reader: quoted fields, doubled quotes, embedded newlines.</summary>
    private static IEnumerable<List<string>> ReadRows(string text)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                yield return row;
                row = [];
            }
            else if (c != '﻿') field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}

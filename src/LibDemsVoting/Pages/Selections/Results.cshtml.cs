using System.Text;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Selections;

/// <summary>Anonymised ballots and the STV count. Only the selection's returning officer may view this.</summary>
public class ResultsModel(AppDbContext db) : PageModel
{
    public Selection Selection { get; set; } = null!;
    public List<Candidate> Candidates { get; set; } = [];
    public List<Ballot> Ballots { get; set; } = [];
    public int Electorate { get; set; }
    public StvResult Result { get; set; } = null!;

    public string NameOf(int candidateId) => Candidates.FirstOrDefault(c => c.Id == candidateId)?.Name ?? "?";

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var denied = await LoadAsync(id);
        if (denied is not null) return denied;

        Result = StvCounter.Count(
            Candidates.Select(c => c.Id).ToList(),
            Ballots.Select(b => b.PreferenceIds),
            Selection.Seats,
            tieBreakSeed: Selection.Id);
        return Page();
    }

    /// <summary>Raw ballots as CSV: one row per ballot, one column per preference.</summary>
    public async Task<IActionResult> OnGetCsvAsync(int id)
    {
        var denied = await LoadAsync(id);
        if (denied is not null) return denied;

        var sb = new StringBuilder();
        sb.AppendLine("Ballot," + string.Join(',', Enumerable.Range(1, Candidates.Count).Select(i => $"Preference {i}")));
        foreach (var b in Ballots)
            sb.AppendLine(Short(b) + "," + string.Join(',', b.PreferenceIds.Select(p => Csv(NameOf(p)))));
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"ballots-{id}.csv");
    }

    /// <summary>Ballots in BLT format, readable by OpenSTV and other STV counting software.</summary>
    public async Task<IActionResult> OnGetBltAsync(int id)
    {
        var denied = await LoadAsync(id);
        if (denied is not null) return denied;

        var index = Candidates.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i + 1);
        var sb = new StringBuilder();
        sb.AppendLine($"{Candidates.Count} {Selection.Seats}");
        foreach (var b in Ballots)
            sb.AppendLine("1 " + string.Join(' ', b.PreferenceIds.Where(index.ContainsKey).Select(p => index[p])) + " 0");
        sb.AppendLine("0");
        foreach (var c in Candidates) sb.AppendLine(Quote(c.Name));
        sb.AppendLine(Quote(Selection.Name));
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/plain", $"ballots-{id}.blt");
    }

    private async Task<IActionResult?> LoadAsync(int id)
    {
        var s = await db.Selections.Include(x => x.ReturningOfficer).SingleOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        if (s.ReturningOfficerId != User.UserId()) return Forbid();

        Selection = s;
        Candidates = await db.Candidates.Where(c => c.SelectionId == id).OrderBy(c => c.SortOrder).ToListAsync();
        // Ordered by random id, so the listing reveals nothing about the order ballots were cast in.
        Ballots = await db.Ballots.Where(b => b.SelectionId == id).OrderBy(b => b.Id).ToListAsync();
        Electorate = await db.Voters.CountAsync(v => v.SelectionId == id);
        return null;
    }

    public static string Short(Ballot b) => b.Id.ToString("N")[..8].ToUpperInvariant();

    private static string Csv(string s) => s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

    private static string Quote(string s) => "\"" + s.Replace("\"", "'") + "\"";
}

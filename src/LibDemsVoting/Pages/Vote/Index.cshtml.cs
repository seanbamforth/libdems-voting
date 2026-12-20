using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Vote;

public enum BallotState { Unknown, Open, Closed, AlreadyVoted }

public class IndexModel(AppDbContext db, BallotBox box) : PageModel
{
    public BallotState State { get; set; }
    public Voter? Voter { get; set; }
    public Selection? Selection { get; set; }
    public List<Candidate> Candidates { get; set; } = [];
    public string? Error { get; set; }

    /// <summary>Preference number chosen for each candidate id (blank = not ranked).</summary>
    [BindProperty]
    public Dictionary<int, int?> Ranks { get; set; } = [];

    public async Task<IActionResult> OnGetAsync(string token)
    {
        await LoadAsync(token);
        if (Voter is not null && Voter.LinkOpenedAtUtc is null)
        {
            Voter.LinkOpenedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string token)
    {
        await LoadAsync(token);
        if (State != BallotState.Open) return Page();

        var chosen = Ranks.Where(r => r.Value is not null).OrderBy(r => r.Value).ToList();
        var numbers = chosen.Select(r => r.Value!.Value).ToList();
        if (chosen.Count == 0)
            Error = "Please put a 1 next to your first choice.";
        else if (!numbers.SequenceEqual(Enumerable.Range(1, numbers.Count)))
            Error = "Please number your choices 1, 2, 3 and so on without gaps or repeats.";
        if (Error is not null) return Page();

        var outcome = await box.CastAsync(token, chosen.Select(r => r.Key).ToList());
        switch (outcome)
        {
            case CastOutcome.Accepted:
                return RedirectToPage("Done");
            case CastOutcome.Invalid:
                Error = "Your ballot could not be read. Please try again.";
                return Page();
            default:
                await LoadAsync(token);
                return Page();
        }
    }

    private async Task LoadAsync(string token)
    {
        Voter = string.IsNullOrEmpty(token) ? null : await db.Voters
            .Include(v => v.Selection!).ThenInclude(s => s.ReturningOfficer)
            .SingleOrDefaultAsync(v => v.Token == token);
        Selection = Voter?.Selection;
        if (Voter is null || Selection is null) { State = BallotState.Unknown; return; }

        Candidates = await db.Candidates.Where(c => c.SelectionId == Selection.Id).OrderBy(c => c.SortOrder).ToListAsync();
        State = Voter.HasVoted ? BallotState.AlreadyVoted
              : Selection.IsClosed ? BallotState.Closed
              : BallotState.Open;
    }
}

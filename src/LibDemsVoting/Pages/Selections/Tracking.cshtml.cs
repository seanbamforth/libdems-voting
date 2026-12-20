using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Selections;

/// <summary>Shows who has been sent, opened and acted on their voting email.</summary>
public class TrackingModel(AppDbContext db, VoterEmailSender sender) : PageModel
{
    public Selection Selection { get; set; } = null!;
    public bool IsReturningOfficer { get; set; }
    public List<Voter> Voters { get; set; } = [];
    public List<Voter> AllVoters { get; set; } = [];

    [BindProperty(SupportsGet = true)]
    public string Filter { get; set; } = "all";

    /// <summary>Opened = tracking image loaded or link followed (many mail clients block images).</summary>
    public static bool IsOpened(Voter v) => v.EmailOpenedAtUtc != null || v.LinkOpenedAtUtc != null;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var s = await db.Selections.Include(x => x.ReturningOfficer).SingleOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        Selection = s;
        IsReturningOfficer = s.ReturningOfficerId == User.UserId();
        AllVoters = await db.Voters.Where(v => v.SelectionId == id).OrderBy(v => v.Name).ToListAsync();
        Voters = Filter switch
        {
            "opened" => AllVoters.Where(IsOpened).ToList(),
            "unopened" => AllVoters.Where(v => v.EmailSentAtUtc != null && !IsOpened(v)).ToList(),
            "unsent" => AllVoters.Where(v => v.EmailSentAtUtc == null).ToList(),
            "failed" => AllVoters.Where(v => v.EmailError != null).ToList(),
            _ => AllVoters,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostResendAsync(int id, int voterId)
    {
        var voter = await db.Voters
            .Include(v => v.Selection!).ThenInclude(s => s.ReturningOfficer)
            .SingleOrDefaultAsync(v => v.Id == voterId && v.SelectionId == id);
        if (voter?.Selection is null) return NotFound();

        if (voter.Selection.IsClosed) TempData["Error"] = "Voting has closed.";
        else if (voter.HasVoted) TempData["Error"] = $"{voter.Name} has already voted.";
        else
        {
            var result = await sender.SendAsync(voter.Selection, [voter], HttpContext.RequestAborted);
            await db.SaveChangesAsync();
            if (result.Problem is not null) TempData["Error"] = result.Problem;
            else if (result.Failed > 0) TempData["Error"] = $"Sending to {voter.Email} failed: {voter.EmailError}";
            else TempData["Message"] = $"Email sent to {voter.Email}.";
        }
        return RedirectToPage(new { id, Filter });
    }
}

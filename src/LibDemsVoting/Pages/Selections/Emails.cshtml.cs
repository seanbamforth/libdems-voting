using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Selections;

public class EmailsModel(AppDbContext db, VoterEmailSender sender, SiteSettings settings) : PageModel
{
    public Selection Selection { get; set; } = null!;
    public bool IsReturningOfficer { get; set; }
    public int NotSentCount { get; set; }
    public int NotVotedCount { get; set; }
    public string SiteRootUrl { get; set; } = "";

    [BindProperty, Required, MaxLength(300)]
    public string Subject { get; set; } = "";

    [BindProperty, Required]
    public string Body { get; set; } = "";

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        Subject = Selection.EmailSubject;
        Body = Selection.EmailBody;
        return Page();
    }

    private async Task<bool> LoadAsync(int id)
    {
        var s = await db.Selections.Include(x => x.ReturningOfficer).SingleOrDefaultAsync(x => x.Id == id);
        if (s is null) return false;
        Selection = s;
        IsReturningOfficer = s.ReturningOfficerId == User.UserId();
        NotSentCount = await db.Voters.CountAsync(v => v.SelectionId == id && v.EmailSentAtUtc == null);
        NotVotedCount = await db.Voters.CountAsync(v => v.SelectionId == id && !v.HasVoted);
        SiteRootUrl = (await settings.GetAsync()).SiteRootUrl;
        return true;
    }

    public async Task<IActionResult> OnPostSaveAsync(int id) => await SaveAndSendAsync(id, audience: null);

    /// <param name="audience">"new" = voters not yet emailed; "reminder" = everyone who has not voted.</param>
    public async Task<IActionResult> OnPostSendAsync(int id, string audience) => await SaveAndSendAsync(id, audience);

    private async Task<IActionResult> SaveAndSendAsync(int id, string? audience)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (Body is not null && !Body.Contains("{Link}"))
            ModelState.AddModelError(nameof(Body), "The message must contain {Link} so voters receive their voting link.");
        if (!ModelState.IsValid) return Page();

        Selection.EmailSubject = Subject.Trim();
        Selection.EmailBody = Body ?? "";
        await db.SaveChangesAsync();

        if (audience is null)
        {
            TempData["Message"] = "Email template saved.";
            return RedirectToPage(new { id });
        }
        if (Selection.IsClosed)
        {
            TempData["Error"] = "Voting has closed, so no emails were sent.";
            return RedirectToPage(new { id });
        }

        var query = db.Voters.Where(v => v.SelectionId == id);
        query = audience == "reminder" ? query.Where(v => !v.HasVoted) : query.Where(v => v.EmailSentAtUtc == null);
        var voters = await query.ToListAsync();
        if (voters.Count == 0)
        {
            TempData["Error"] = "There is nobody to send to.";
            return RedirectToPage(new { id });
        }

        var result = await sender.SendAsync(Selection, voters, HttpContext.RequestAborted);
        await db.SaveChangesAsync();

        if (result.Problem is not null) TempData["Error"] = result.Problem;
        else
        {
            TempData["Message"] = $"Sent {result.Sent} email(s).";
            if (result.Failed > 0) TempData["Error"] = $"{result.Failed} email(s) failed. See the Email status page for details.";
        }
        return RedirectToPage(new { id });
    }
}

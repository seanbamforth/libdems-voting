using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Selections;

/// <summary>Creates a new selection (no id) or edits an existing one.</summary>
public class EditModel(AppDbContext db, TimeDisplay time) : PageModel
{
    public const string Ron = "Re-open Nominations (RON)";

    public class SelectionInput
    {
        [Required, MaxLength(200)]
        public string Name { get; set; } = "";

        [Range(1, 50), Display(Name = "Number of places to fill")]
        public int Seats { get; set; } = 1;

        [Required, Display(Name = "Returning officer")]
        public int? ReturningOfficerId { get; set; }

        [Required, Display(Name = "Last date/time to vote")]
        public DateTime? ClosesAtLocal { get; set; }

        [Required, Display(Name = "Candidates (one per line, in ballot paper order)")]
        public string Candidates { get; set; } = "";

        [Display(Name = $"Add '{Ron}' as an option")]
        public bool IncludeRon { get; set; } = true;
    }

    [BindProperty]
    public SelectionInput Input { get; set; } = new();

    public int? Id { get; set; }
    public bool CandidatesLocked { get; set; }
    public List<SelectListItem> Officers { get; set; } = [];

    public async Task<IActionResult> OnGetAsync(int? id)
    {
        Id = id;
        if (id is not null)
        {
            var s = await db.Selections.Include(x => x.Candidates).SingleOrDefaultAsync(x => x.Id == id);
            if (s is null) return NotFound();
            var names = s.Candidates.OrderBy(c => c.SortOrder).Select(c => c.Name).ToList();
            Input = new SelectionInput
            {
                Name = s.Name,
                Seats = s.Seats,
                ReturningOfficerId = s.ReturningOfficerId,
                ClosesAtLocal = time.ToLocal(s.ClosesAtUtc),
                IncludeRon = names.Remove(Ron),
                Candidates = string.Join(Environment.NewLine, names),
            };
            CandidatesLocked = await db.Ballots.AnyAsync(b => b.SelectionId == id);
        }
        else
        {
            Input.ReturningOfficerId = User.UserId();
            Input.ClosesAtLocal = time.ToLocal(DateTime.UtcNow).Date.AddDays(14).AddHours(12);
        }
        await LoadOfficersAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int? id)
    {
        Id = id;
        Selection? selection = null;
        if (id is not null)
        {
            selection = await db.Selections.Include(x => x.Candidates).SingleOrDefaultAsync(x => x.Id == id);
            if (selection is null) return NotFound();
            CandidatesLocked = await db.Ballots.AnyAsync(b => b.SelectionId == id);
        }

        var names = (Input.Candidates ?? "")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(n => n.Length > 0 && n != Ron)
            .ToList();
        if (Input.IncludeRon) names.Add(Ron);

        if (CandidatesLocked)
        {
            // Those fields are disabled in the form, so nothing was posted for them.
            ModelState.Remove("Input.Candidates");
            ModelState.Remove("Input.Seats");
        }
        else
        {
            if (names.Count < 2)
                ModelState.AddModelError("Input.Candidates", "Enter at least two options (RON counts as one).");
            if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
                ModelState.AddModelError("Input.Candidates", "Candidate names must be unique.");
            if (names.Any(n => n.Length > 200))
                ModelState.AddModelError("Input.Candidates", "Candidate names must be 200 characters or fewer.");
            if (Input.Seats >= names.Count)
                ModelState.AddModelError("Input.Seats", "There must be more options than places to fill.");
        }
        if (Input.ReturningOfficerId is int ro && !await db.Users.AnyAsync(u => u.Id == ro))
            ModelState.AddModelError("Input.ReturningOfficerId", "Choose a returning officer.");

        if (!ModelState.IsValid)
        {
            await LoadOfficersAsync();
            return Page();
        }

        if (selection is null)
        {
            selection = new Selection
            {
                EmailSubject = VoterEmailSender.DefaultSubject,
                EmailBody = VoterEmailSender.DefaultBody,
            };
            db.Selections.Add(selection);
        }

        selection.Name = Input.Name.Trim();
        selection.ReturningOfficerId = Input.ReturningOfficerId!.Value;
        selection.ClosesAtUtc = time.ToUtc(Input.ClosesAtLocal!.Value);

        if (!CandidatesLocked)
        {
            selection.Seats = Input.Seats;
            SyncCandidates(selection, names);
        }

        await db.SaveChangesAsync();
        TempData["Message"] = CandidatesLocked
            ? "Selection saved. Candidates and places were not changed because votes have already been cast."
            : "Selection saved.";
        return RedirectToPage("Details", new { id = selection.Id });
    }

    private void SyncCandidates(Selection selection, List<string> names)
    {
        var existing = selection.Candidates.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var gone in selection.Candidates.Where(c => !names.Contains(c.Name, StringComparer.OrdinalIgnoreCase)).ToList())
            db.Candidates.Remove(gone);
        for (var i = 0; i < names.Count; i++)
        {
            if (existing.TryGetValue(names[i], out var c)) { c.Name = names[i]; c.SortOrder = i; }
            else selection.Candidates.Add(new Candidate { Name = names[i], SortOrder = i });
        }
    }

    private async Task LoadOfficersAsync()
    {
        Officers = await db.Users.OrderBy(u => u.DisplayName)
            .Select(u => new SelectListItem(u.DisplayName + " (" + u.Email + ")", u.Id.ToString()))
            .ToListAsync();
    }
}

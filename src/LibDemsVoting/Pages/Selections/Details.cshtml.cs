using System.ComponentModel.DataAnnotations;
using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages.Selections;

public class DetailsModel(AppDbContext db) : PageModel
{
    public Selection Selection { get; set; } = null!;
    public List<Voter> Voters { get; set; } = [];
    public bool IsReturningOfficer { get; set; }
    public List<string> ImportErrors { get; set; } = [];

    [BindProperty, Display(Name = "Name")]
    public string? NewName { get; set; }

    [BindProperty, EmailAddress, Display(Name = "Email")]
    public string? NewEmail { get; set; }

    [BindProperty, Display(Name = "Membership number")]
    public string? NewMembershipNumber { get; set; }

    public async Task<IActionResult> OnGetAsync(int id) =>
        await LoadAsync(id) ? Page() : NotFound();

    private async Task<bool> LoadAsync(int id)
    {
        var s = await db.Selections
            .Include(x => x.ReturningOfficer)
            .Include(x => x.Candidates.OrderBy(c => c.SortOrder))
            .SingleOrDefaultAsync(x => x.Id == id);
        if (s is null) return false;
        Selection = s;
        Voters = await db.Voters.Where(v => v.SelectionId == id).OrderBy(v => v.Name).ToListAsync();
        IsReturningOfficer = s.ReturningOfficerId == User.UserId();
        return true;
    }

    public async Task<IActionResult> OnPostImportAsync(int id, IFormFile? file)
    {
        if (!await db.Selections.AnyAsync(s => s.Id == id)) return NotFound();
        if (file is null || file.Length == 0)
        {
            TempData["Error"] = "Choose a CSV file to import.";
            return RedirectToPage(new { id });
        }
        if (file.Length > 10 * 1024 * 1024)
        {
            TempData["Error"] = "The file is too large (10 MB maximum).";
            return RedirectToPage(new { id });
        }

        string text;
        using (var reader = new StreamReader(file.OpenReadStream()))
            text = await reader.ReadToEndAsync();

        var parsed = VoterCsvParser.Parse(text);
        var existing = (await db.Voters.Where(v => v.SelectionId == id).Select(v => v.Email).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int added = 0, duplicates = 0;
        foreach (var v in parsed.Voters)
        {
            if (!existing.Add(v.Email)) { duplicates++; continue; }
            db.Voters.Add(new Voter
            {
                SelectionId = id,
                Name = v.Name.Length > 0 ? Truncate(v.Name, 200) : v.Email,
                Email = Truncate(v.Email, 256),
                MembershipNumber = v.MembershipNumber is null ? null : Truncate(v.MembershipNumber, 100),
                Token = Tokens.New(),
            });
            added++;
        }
        await db.SaveChangesAsync();

        TempData["Message"] = $"Imported {added} voter(s)." + (duplicates > 0 ? $" {duplicates} duplicate email address(es) skipped." : "");
        if (parsed.Errors.Count > 0)
            TempData["Error"] = string.Join(" ", parsed.Errors.Take(10)) + (parsed.Errors.Count > 10 ? $" ...and {parsed.Errors.Count - 10} more." : "");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddVoterAsync(int id)
    {
        if (string.IsNullOrWhiteSpace(NewEmail))
            ModelState.AddModelError(nameof(NewEmail), "Enter an email address.");
        var email = NewEmail?.Trim() ?? "";
        if (await db.Voters.AnyAsync(v => v.SelectionId == id && v.Email.ToLower() == email.ToLower()))
            ModelState.AddModelError(nameof(NewEmail), "That email address is already on the list.");
        if (!ModelState.IsValid)
        {
            if (!await LoadAsync(id)) return NotFound();
            return Page();
        }

        db.Voters.Add(new Voter
        {
            SelectionId = id,
            Name = string.IsNullOrWhiteSpace(NewName) ? email : NewName.Trim(),
            Email = email,
            MembershipNumber = string.IsNullOrWhiteSpace(NewMembershipNumber) ? null : NewMembershipNumber.Trim(),
            Token = Tokens.New(),
        });
        await db.SaveChangesAsync();
        TempData["Message"] = $"Added {email}.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteVoterAsync(int id, int voterId)
    {
        var voter = await db.Voters.SingleOrDefaultAsync(v => v.Id == voterId && v.SelectionId == id);
        if (voter is null) return NotFound();
        if (voter.HasVoted)
            TempData["Error"] = "This person has already voted, so they cannot be removed.";
        else
        {
            db.Voters.Remove(voter);
            await db.SaveChangesAsync();
            TempData["Message"] = $"Removed {voter.Email}. Their voting link no longer works.";
        }
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteSelectionAsync(int id)
    {
        var s = await db.Selections.FindAsync(id);
        if (s is null) return NotFound();
        if (await db.Ballots.AnyAsync(b => b.SelectionId == id))
        {
            TempData["Error"] = "Votes have been cast, so this selection cannot be deleted.";
            return RedirectToPage(new { id });
        }
        db.Selections.Remove(s);
        await db.SaveChangesAsync();
        TempData["Message"] = $"Deleted {s.Name}.";
        return RedirectToPage("/Index");
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

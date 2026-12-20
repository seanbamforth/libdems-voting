using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Pages;

public class IndexModel(AppDbContext db) : PageModel
{
    public record Row(Selection Selection, int Voters, int Voted, int Candidates);

    public List<Row> Rows { get; set; } = [];
    public int CurrentUserId { get; set; }

    public async Task OnGetAsync()
    {
        CurrentUserId = User.UserId();
        Rows = await db.Selections
            .Include(s => s.ReturningOfficer)
            .OrderByDescending(s => s.ClosesAtUtc)
            .Select(s => new Row(s, s.Voters.Count, s.Voters.Count(v => v.HasVoted), s.Candidates.Count))
            .ToListAsync();
    }
}

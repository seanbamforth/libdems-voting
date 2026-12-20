using LibDemsVoting.Data;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Services;

public enum CastOutcome { Accepted, UnknownToken, Closed, AlreadyVoted, Invalid }

public class BallotBox(AppDbContext db)
{
    /// <summary>
    /// Records a ballot and marks the voter as having voted, atomically. The ballot row holds no
    /// reference to the voter and no timestamp.
    /// </summary>
    public async Task<CastOutcome> CastAsync(string token, IReadOnlyList<int> preferences)
    {
        var voter = await db.Voters
            .Include(v => v.Selection!).ThenInclude(s => s.Candidates)
            .SingleOrDefaultAsync(v => v.Token == token);
        if (voter?.Selection is null) return CastOutcome.UnknownToken;

        var selection = voter.Selection;
        if (selection.IsClosed) return CastOutcome.Closed;
        if (voter.HasVoted) return CastOutcome.AlreadyVoted;

        var valid = selection.Candidates.Select(c => c.Id).ToHashSet();
        if (preferences.Count == 0 || preferences.Distinct().Count() != preferences.Count || !preferences.All(valid.Contains))
            return CastOutcome.Invalid;

        await using var tx = await db.Database.BeginTransactionAsync();
        // Conditional update guards against double submission from two tabs at once.
        var updated = await db.Voters
            .Where(v => v.Id == voter.Id && !v.HasVoted)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.HasVoted, true));
        if (updated == 0) return CastOutcome.AlreadyVoted;

        db.Ballots.Add(new Ballot { SelectionId = selection.Id, Preferences = string.Join(',', preferences) });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return CastOutcome.Accepted;
    }
}

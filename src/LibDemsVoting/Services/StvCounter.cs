namespace LibDemsVoting.Services;

/// <param name="Votes">Vote value held by each continuing candidate at the start of the round.</param>
/// <param name="NonTransferable">Vote value on ballots with no further continuing preference.</param>
public record StvRound(
    int Number,
    IReadOnlyDictionary<int, decimal> Votes,
    decimal NonTransferable,
    IReadOnlyList<int> ElectedThisRound,
    int? ExcludedThisRound,
    string Note);

public record StvResult(
    int Seats,
    int ValidBallots,
    decimal Quota,
    IReadOnlyList<StvRound> Rounds,
    IReadOnlyList<int> Elected);

/// <summary>
/// Single Transferable Vote count using the Droop quota and fractional (Gregory) surplus transfers.
/// With one seat this is equivalent to the Alternative Vote / Instant Runoff.
/// </summary>
public static class StvCounter
{
    private const int Precision = 5;

    /// <param name="candidateIds">All candidates standing.</param>
    /// <param name="ballots">Each ballot is a list of candidate ids in preference order.</param>
    /// <param name="seats">Number of places to fill.</param>
    /// <param name="tieBreakSeed">Seed for drawing lots, so the same data always gives the same result.</param>
    public static StvResult Count(IReadOnlyList<int> candidateIds, IEnumerable<IReadOnlyList<int>> ballots, int seats, int tieBreakSeed = 0)
    {
        var known = candidateIds.ToHashSet();
        var valid = ballots
            .Select(b => b.Where(known.Contains).Distinct().ToList())
            .Where(b => b.Count > 0)
            .ToList();

        var rounds = new List<StvRound>();
        var elected = new List<int>();
        if (valid.Count == 0 || seats < 1)
            return new StvResult(seats, valid.Count, 0, rounds, elected);

        var quota = Math.Floor((decimal)valid.Count / (seats + 1)) + 1;
        var weights = Enumerable.Repeat(1m, valid.Count).ToArray();
        var continuing = candidateIds.ToList();
        var history = new List<IReadOnlyDictionary<int, decimal>>();
        var lots = new Random(tieBreakSeed);

        while (elected.Count < seats && continuing.Count > 0)
        {
            // Tally each ballot to its highest continuing preference.
            var tally = continuing.ToDictionary(c => c, _ => 0m);
            var holder = new int?[valid.Count];
            var nonTransferable = 0m;
            for (var i = 0; i < valid.Count; i++)
            {
                var next = valid[i].FirstOrDefault(tally.ContainsKey, -1);
                if (next == -1) { nonTransferable += weights[i]; continue; }
                holder[i] = next;
                tally[next] += weights[i];
            }
            foreach (var c in continuing) tally[c] = Math.Round(tally[c], Precision);
            history.Add(tally);

            var number = rounds.Count + 1;
            var reached = continuing.Where(c => tally[c] >= quota).OrderByDescending(c => tally[c]).ToList();

            if (reached.Count > 0)
            {
                var toElect = reached.Take(seats - elected.Count).ToList();
                foreach (var c in toElect)
                {
                    elected.Add(c);
                    continuing.Remove(c);
                    var surplus = tally[c] - quota;
                    var factor = tally[c] > 0 ? surplus / tally[c] : 0;
                    for (var i = 0; i < valid.Count; i++)
                        if (holder[i] == c) weights[i] = Math.Round(weights[i] * factor, Precision);
                }
                rounds.Add(new StvRound(number, tally, nonTransferable, toElect, null,
                    "Reached the quota and elected; any surplus is transferred at a fractional value."));
                continue;
            }

            if (continuing.Count <= seats - elected.Count)
            {
                var rest = continuing.OrderByDescending(c => tally[c]).ToList();
                elected.AddRange(rest);
                continuing.Clear();
                rounds.Add(new StvRound(number, tally, nonTransferable, rest, null,
                    "Remaining candidates elected as there are no more candidates than places left."));
                break;
            }

            var (excluded, how) = PickLowest(continuing, tally, history, lots);
            continuing.Remove(excluded);
            rounds.Add(new StvRound(number, tally, nonTransferable, [], excluded,
                "No candidate reached the quota; the lowest candidate is excluded" + how + " and their ballots transferred."));
        }

        return new StvResult(seats, valid.Count, quota, rounds, elected);
    }

    private static (int Candidate, string How) PickLowest(
        List<int> continuing, Dictionary<int, decimal> tally,
        List<IReadOnlyDictionary<int, decimal>> history, Random lots)
    {
        var min = continuing.Min(c => tally[c]);
        var tied = continuing.Where(c => tally[c] == min).ToList();
        if (tied.Count == 1) return (tied[0], "");

        // Look back at earlier rounds: exclude whoever had fewest votes most recently.
        for (var r = history.Count - 2; r >= 0 && tied.Count > 1; r--)
        {
            var earlier = history[r];
            var lowest = tied.Min(c => earlier.GetValueOrDefault(c));
            tied = tied.Where(c => earlier.GetValueOrDefault(c) == lowest).ToList();
        }
        if (tied.Count == 1) return (tied[0], " (tie broken by votes in earlier rounds)");

        var drawn = tied.OrderBy(c => c).ElementAt(lots.Next(tied.Count));
        return (drawn, " (tie broken by lot)");
    }
}

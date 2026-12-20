using LibDemsVoting.Services;

namespace LibDemsVoting.Tests;

public class StvCounterTests
{
    private const int A = 1, B = 2, C = 3, D = 4;

    private static IEnumerable<IReadOnlyList<int>> Ballots(params (int Count, int[] Prefs)[] groups) =>
        groups.SelectMany(g => Enumerable.Repeat<IReadOnlyList<int>>(g.Prefs, g.Count));

    [Fact]
    public void Outright_majority_wins_in_first_round()
    {
        var r = StvCounter.Count([A, B, C], Ballots((6, [A]), (3, [B]), (2, [C])), seats: 1);

        Assert.Equal(6, r.Quota);
        Assert.Equal([A], r.Elected);
        Assert.Single(r.Rounds);
    }

    [Fact]
    public void Lowest_candidate_is_excluded_and_preferences_transfer()
    {
        var r = StvCounter.Count([A, B, C], Ballots((4, [A]), (3, [B]), (2, [C, B])), seats: 1);

        Assert.Equal(5, r.Quota);
        Assert.Equal([B], r.Elected);
        Assert.Equal(C, r.Rounds[0].ExcludedThisRound);
        Assert.Equal(5m, r.Rounds[1].Votes[B]);
    }

    [Fact]
    public void Exhausted_ballots_are_reported_as_non_transferable()
    {
        var r = StvCounter.Count([A, B, C], Ballots((4, [A]), (3, [B]), (2, [C])), seats: 1);

        // C excluded; their ballots have no further preference. B then excluded and A is the last continuing.
        Assert.Equal([A], r.Elected);
        Assert.Equal(2m, r.Rounds[1].NonTransferable);
    }

    [Fact]
    public void Surplus_transfers_at_fractional_value_for_multi_seat()
    {
        var r = StvCounter.Count([A, B, C], Ballots((6, [A, B]), (2, [B]), (2, [C])), seats: 2);

        Assert.Equal(4, r.Quota);
        Assert.Equal(A, r.Elected[0]);
        Assert.Equal(B, r.Elected[1]);
        // A's surplus of 2 spread across 6 ballots at 1/3 each.
        Assert.Equal(4m, Math.Round(r.Rounds[1].Votes[B], 2));
    }

    [Fact]
    public void Tie_for_last_is_broken_by_earlier_round()
    {
        // Round 1: A5 B3 C2 D1 -> D excluded, transfers to C.
        // Round 2: A5 B3 C3 -> B and C tied; C had fewer in round 1 so C is excluded.
        var r = StvCounter.Count([A, B, C, D], Ballots((5, [A]), (3, [B]), (2, [C]), (1, [D, C])), seats: 1);

        Assert.Equal(D, r.Rounds[0].ExcludedThisRound);
        Assert.Equal(C, r.Rounds[1].ExcludedThisRound);
        Assert.Contains("earlier rounds", r.Rounds[1].Note);
        Assert.Equal([A], r.Elected);
    }

    [Fact]
    public void Tie_with_no_history_is_drawn_by_lot()
    {
        var r = StvCounter.Count([A, B, C, D], Ballots((6, [A]), (4, [B]), (3, [C]), (3, [D])), seats: 1);

        Assert.Contains("lot", r.Rounds[0].Note);
        Assert.Contains(r.Rounds[0].ExcludedThisRound, new int?[] { C, D });
    }

    [Fact]
    public void Ballot_with_only_unknown_or_repeated_candidates_is_cleaned()
    {
        var r = StvCounter.Count([A, B], [[99], [A, A, B], [B]], seats: 1);

        Assert.Equal(2, r.ValidBallots);
    }

    [Fact]
    public void Same_input_gives_same_result()
    {
        var ballots = Ballots((2, [A]), (2, [B]), (2, [C]), (1, [D])).ToList();
        var first = StvCounter.Count([A, B, C, D], ballots, 1, tieBreakSeed: 7);
        var second = StvCounter.Count([A, B, C, D], ballots, 1, tieBreakSeed: 7);

        Assert.Equal(first.Elected, second.Elected);
    }

    [Fact]
    public void No_ballots_elects_nobody()
    {
        var r = StvCounter.Count([A, B], [], seats: 1);

        Assert.Empty(r.Elected);
        Assert.Equal(0, r.ValidBallots);
    }
}

using LibDemsVoting.Data;
using LibDemsVoting.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Tests;

public sealed class BallotBoxTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private readonly Selection _selection;
    private readonly Voter _voter;

    public BallotBoxTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();

        var ro = new AppUser { Email = "ro@example.org", DisplayName = "RO" };
        _selection = new Selection
        {
            Name = "Test",
            ReturningOfficer = ro,
            ClosesAtUtc = DateTime.UtcNow.AddDays(1),
            Candidates = [new() { Name = "A" }, new() { Name = "B" }],
        };
        _voter = new Voter { Name = "V", Email = "v@example.org", Token = Tokens.New(), Selection = _selection };
        _db.AddRange(_selection, _voter);
        _db.SaveChanges();
    }

    private int[] CandidateIds => _selection.Candidates.Select(c => c.Id).ToArray();

    [Fact]
    public async Task Accepts_one_vote_then_refuses_a_second()
    {
        var box = new BallotBox(_db);

        Assert.Equal(CastOutcome.Accepted, await box.CastAsync(_voter.Token, [CandidateIds[1], CandidateIds[0]]));
        Assert.Equal(CastOutcome.AlreadyVoted, await box.CastAsync(_voter.Token, [CandidateIds[0]]));

        var ballot = Assert.Single(_db.Ballots.AsNoTracking());
        Assert.Equal(new[] { CandidateIds[1], CandidateIds[0] }, ballot.PreferenceIds);
        Assert.True(_db.Voters.AsNoTracking().Single().HasVoted);
    }

    [Fact]
    public async Task Refuses_votes_after_closing_time()
    {
        _selection.ClosesAtUtc = DateTime.UtcNow.AddMinutes(-1);
        _db.SaveChanges();

        Assert.Equal(CastOutcome.Closed, await new BallotBox(_db).CastAsync(_voter.Token, [CandidateIds[0]]));
        Assert.Empty(_db.Ballots);
    }

    [Fact]
    public async Task Rejects_bad_ballots_and_unknown_tokens()
    {
        var box = new BallotBox(_db);

        Assert.Equal(CastOutcome.Invalid, await box.CastAsync(_voter.Token, []));
        Assert.Equal(CastOutcome.Invalid, await box.CastAsync(_voter.Token, [CandidateIds[0], CandidateIds[0]]));
        Assert.Equal(CastOutcome.Invalid, await box.CastAsync(_voter.Token, [999]));
        Assert.Equal(CastOutcome.UnknownToken, await box.CastAsync("nope", [CandidateIds[0]]));
        Assert.Empty(_db.Ballots);
    }

    [Fact]
    public void Ballot_table_has_no_link_to_voters_or_time()
    {
        var columns = _db.Model.FindEntityType(typeof(Ballot))!.GetProperties().Select(p => p.Name).ToList();

        Assert.Equal(["Id", "Preferences", "SelectionId"], columns.Order());
    }

    public void Dispose()
    {
        _db.Dispose();
        _conn.Dispose();
    }
}

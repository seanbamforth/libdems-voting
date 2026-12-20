using System.ComponentModel.DataAnnotations;

namespace LibDemsVoting.Data;

/// <summary>A backend user. Any user can be appointed returning officer for a selection.</summary>
public class AppUser
{
    public int Id { get; set; }

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [Required, MaxLength(200)]
    public string DisplayName { get; set; } = "";

    public string PasswordHash { get; set; } = "";

    /// <summary>Admins can manage users and site settings.</summary>
    public bool IsAdmin { get; set; }
}

public class Selection
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    /// <summary>Number of places to fill. Usually 1 for a candidate selection.</summary>
    [Range(1, 50)]
    public int Seats { get; set; } = 1;

    public int ReturningOfficerId { get; set; }
    public AppUser? ReturningOfficer { get; set; }

    /// <summary>Last moment a vote can be cast (UTC).</summary>
    public DateTime ClosesAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(300)]
    public string EmailSubject { get; set; } = "";

    public string EmailBody { get; set; } = "";

    public List<Candidate> Candidates { get; set; } = [];
    public List<Voter> Voters { get; set; } = [];

    public bool IsClosed => DateTime.UtcNow > ClosesAtUtc;
}

public class Candidate
{
    public int Id { get; set; }
    public int SelectionId { get; set; }
    public Selection? Selection { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    public int SortOrder { get; set; }
}

/// <summary>
/// A person entitled to vote. Deliberately holds no link to the ballot they cast:
/// only <see cref="HasVoted"/> is recorded, and no timestamp, so ballots cannot be matched back.
/// </summary>
public class Voter
{
    public int Id { get; set; }
    public int SelectionId { get; set; }
    public Selection? Selection { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [MaxLength(100)]
    public string? MembershipNumber { get; set; }

    /// <summary>Secret token embedded in the voting link.</summary>
    [Required, MaxLength(64)]
    public string Token { get; set; } = "";

    public DateTime? EmailSentAtUtc { get; set; }
    public string? EmailError { get; set; }

    /// <summary>Set when the tracking image in the email is loaded.</summary>
    public DateTime? EmailOpenedAtUtc { get; set; }

    /// <summary>Set when the voting link is first followed.</summary>
    public DateTime? LinkOpenedAtUtc { get; set; }

    public bool HasVoted { get; set; }
}

/// <summary>An anonymous ballot. Has a random id and no reference to a voter or time.</summary>
public class Ballot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int SelectionId { get; set; }
    public Selection? Selection { get; set; }

    /// <summary>Candidate ids in preference order, comma separated.</summary>
    [Required]
    public string Preferences { get; set; } = "";

    public IReadOnlyList<int> PreferenceIds =>
        Preferences.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
}

public class AppSetting
{
    [Key, MaxLength(100)]
    public string Key { get; set; } = "";
    public string? Value { get; set; }
}

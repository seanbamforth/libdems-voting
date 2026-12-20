using LibDemsVoting.Services;

namespace LibDemsVoting.Tests;

public class VoterCsvParserTests
{
    [Fact]
    public void Reads_name_email_and_membership_with_header()
    {
        var r = VoterCsvParser.Parse("Name,Email,Membership Number\r\nJo Bloggs,jo@example.org,12345\r\n");

        var v = Assert.Single(r.Voters);
        Assert.Equal(new ImportedVoter("Jo Bloggs", "jo@example.org", "12345"), v);
        Assert.Empty(r.Errors);
    }

    [Fact]
    public void Joins_first_and_last_name_columns_in_any_order()
    {
        var r = VoterCsvParser.Parse("Email Address,Surname,First Name\nsam@example.org,Smith,Sam\n");

        Assert.Equal("Sam Smith", Assert.Single(r.Voters).Name);
    }

    [Fact]
    public void Handles_quoted_fields_with_commas_and_quotes()
    {
        var r = VoterCsvParser.Parse("Name,Email\n\"O'Brien, \"\"Pat\"\"\",pat@example.org\n");

        Assert.Equal("O'Brien, \"Pat\"", Assert.Single(r.Voters).Name);
    }

    [Fact]
    public void No_header_assumes_name_then_email()
    {
        var r = VoterCsvParser.Parse("Alex,alex@example.org");

        Assert.Equal(new ImportedVoter("Alex", "alex@example.org", null), Assert.Single(r.Voters));
    }

    [Fact]
    public void Invalid_emails_are_reported_and_skipped()
    {
        var r = VoterCsvParser.Parse("Name,Email\nA,not-an-email\nB,b@example.org\n\n");

        Assert.Single(r.Voters);
        Assert.Single(r.Errors);
        Assert.Contains("Line 2", r.Errors[0]);
    }
}

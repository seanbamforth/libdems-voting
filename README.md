# Candidate Selection Voting

An ASP.NET Core (.NET 10, Razor Pages) web app for running candidate selection ballots by email, counted using the Single Transferable Vote.

## Running

```
cd src/LibDemsVoting
dotnet run
```

Open the site, create the first administrator account when prompted, then fill in **Settings** (website root URL, time zone, SMTP).
Data is kept in SQLite at `src/LibDemsVoting/App_Data/voting.db` (override with `ConnectionStrings:Default`).

If the SMTP host is left blank, emails are written as `.eml` files to `App_Data/outbox` instead of being sent, which is useful for testing.

## Configuration and secrets

The only environment variable you may need is `ConnectionStrings__Default`, which moves the database; see `.env.example`.
The app does not load `.env` files itself, so export the variable first. In bash:

```
cp .env.example .env   # then edit it
set -a; . ./.env; set +a
cd src/LibDemsVoting && dotnet run
```

SMTP details are entered on the **Settings** page and stored unencrypted in the database, alongside voter details and voting links.
Login cookie keys are in `App_Data/keys`. Keep `App_Data`, any database file and `.env` private: all are ignored by git and must never be committed.

## Workflow

1. **New selection**: enter the name, candidates (one per line, with optional RON), the number of places, the returning officer and the last date/time to vote.
2. **Voters**: import a CSV with `Email` and `Name` (or `First Name`/`Last Name`) columns, plus optional `Membership Number`.
3. **Send emails**: edit the template (`{Name}`, `{Link}`, `{Selection}`, `{ClosesAt}`, `{ReturningOfficer}`) and send to everyone not yet emailed, or send a reminder to everyone who hasn't voted.
4. **Email status**: shows who has been sent, opened (tracking image loaded or link followed), and voted, with per-voter resend.
5. Voters follow their personal link (`/vote/{token}`), number the candidates in order of preference and press **OK**.
6. **Votes & result**: visible only to the selection's returning officer. Shows whether voting has closed, turnout, the STV count round by round, and the raw anonymised ballots (also downloadable as CSV or BLT for OpenSTV).

## Anonymity

Ballots are stored in a separate table with a random id, the selection id and the ordered preferences only; no voter reference and no timestamp.
The voter record holds just a `HasVoted` flag. Both are written in one transaction, and ballots are listed in random order.

## Counting

`Services/StvCounter.cs`: Droop quota, fractional (Gregory) surplus transfers, exclusion of the lowest candidate with ties broken by earlier rounds and then by a deterministic lot.
With one place this is the same as the Alternative Vote.

## Tests

```
dotnet test
```

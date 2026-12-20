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

### Known limitation: ballots can be linked to voters by someone with the database file

The app's own pages and downloads do not reveal who cast which ballot, but the database file can:

- SQLite gives every row in the `Ballots` table a hidden `rowid`, normally in sequence, which reveals the order in which votes were cast.
- The `Voters` table records when each person first opened their voting link (`LinkOpenedAtUtc`).

Anyone who can read the database, its `-wal` file or a backup could compare the two and make a good guess at how individuals voted, especially in a small ballot.

This is not yet fixed. Until it is, restrict access to the server, `App_Data` and any backups, and do not rely on the app where ballots must stay secret from whoever runs the server.
The main fix would be to make `Ballots` a `WITHOUT ROWID` table, so that rows are stored by random id. Traces of the voting order could still remain in the `-wal` file and in backups taken while voting is open.

## Counting

`Services/StvCounter.cs`: Droop quota, fractional (Gregory) surplus transfers, exclusion of the lowest candidate with ties broken by earlier rounds and then by a deterministic lot.
With one place this is the same as the Alternative Vote.

## Tests

```
dotnet test
```

## License

Released under the [MIT License](LICENSE). The third-party libraries in `src/LibDemsVoting/wwwroot/lib` keep their own licenses.

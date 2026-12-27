# SportsWeek API

Backend of the university Sports Week system: sessions, sports, teams, schedules, live scoring and results.
The website is in a separate repository (`sporty`).

ASP.NET Web API 5.3 on .NET Framework 4.7.2, Entity Framework 6 (database first), SQL Server.

## Run it

1. **Database** – in SQL Server create an empty database `SportsWeekdb` and run `Database/schema.sql`.
   If you already have the database, keep it. `Database/upgrade-existing.sql` adds optional indexes to it.
2. **Settings** – copy `SportsWeek/Secrets.config.example` to `SportsWeek/Secrets.config` and fill it in.
   That file is ignored by git. On a server you can use environment variables instead:

   | Secrets.config key | Environment variable | Meaning |
   | --- | --- | --- |
   | `SqlConnectionString` | `SPORTSWEEK_SqlConnectionString` | SQL Server connection. Without it the Windows-login connection in `Web.config` is used. |
   | `JwtSecret` | `SPORTSWEEK_JwtSecret` | Random text, 32+ characters, that signs logins. Without it everyone is logged out on each restart. |
   | `AllowedOrigins` | `SPORTSWEEK_AllowedOrigins` | Address of the website, comma separated. Default `http://localhost:4200`. |

3. **Start** – open `SportsWeek.sln` in Visual Studio 2022 and press F5.
4. **First admin** – register on the website, then run once:
   `UPDATE Users SET role = 'Admin' WHERE registration_no = 'your-reg-no'`

Publish with the **Release** configuration: it turns off debug mode and the API help pages.

## Upgrading an old database

Passwords used to be stored as plain text. Each one is hashed when its owner next logs in.
To hash all of them at once, call `POST api/user/hashOldPasswords` as an admin. This cannot be undone, so back up first.

## Security rules

- Every endpoint needs a login unless it is marked `[AllowAnonymous]`; staff endpoints check the role.
- Event managers can only change the sport assigned to them, captains only their own team.
- The server decides who the caller is from the login token, never from an id in the request.
- Uploads are accepted only when the content is a JPG, PNG, GIF or WebP image.

## Meaning of `Fixtures.winner_id`

| Value | Meaning |
| --- | --- |
| `NULL` | not started |
| `0` | being played |
| `-1` | draw (league matches only) |
| team id | winner |

A knock-out match that ends level needs the winner of the tie-break.

## Tests

`dotnet test SportsWeek.Tests` checks the cricket and tournament rules, passwords, tokens and image checks.
GitHub Actions builds the API and runs them on every push.

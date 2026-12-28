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
   | `AllowedOrigins` | `SPORTSWEEK_AllowedOrigins` | Only when the website runs at another address than the API: that address, comma separated. |
   | `RequestsPerMinute` | `SPORTSWEEK_RequestsPerMinute` | Requests one address may send per minute. Default 600. |
   | `LoginsPerMinute` | `SPORTSWEEK_LoginsPerMinute` | Logins and registrations one address may send per minute. Default 30. |
   | `DatabaseTimeoutSeconds` | `SPORTSWEEK_DatabaseTimeoutSeconds` | A database query that takes longer is stopped. Default 15. |

3. **Start** – open `SportsWeek.sln` in Visual Studio 2022 and press F5.
4. **First admin** – register on the website, then run once:
   `UPDATE Users SET role = 'Admin' WHERE registration_no = 'your-reg-no'`

Publish with the **Release** configuration: it turns off debug mode and the API help pages.

## Website and API on one address

Copy the contents of `dist/sporty/browser` (from `npm run build` in the website repository) into the published
folder of the API, next to `Web.config`. The API then serves the website too, with its Brotli copies.
This is the recommended way: the login cookie is not sent between two different sites.

## Backups

The server saves the database once a day in `App_Data/backups` and keeps the newest 14 copies. An admin can make
and download copies on the **Backups** page. Download one regularly: the copies are on the same server as the site.
Uploaded pictures are files, so they have their own download on that page.

To restore, run `Database/schema.sql` on an **empty** database, then `database.sql` from the zip file.
Copy the folders of the pictures zip into the published folder.

## Upgrading an old database

Passwords used to be stored as plain text. Each one is hashed when its owner next logs in.
To hash all of them at once, call `POST api/user/hashOldPasswords` as an admin. This cannot be undone, so back up first.

## Security rules

- Every endpoint needs a login unless it is marked `[AllowAnonymous]`; staff endpoints check the role.
- Event managers can only change the sport assigned to them, captains only their own team.
- The login is an HttpOnly, SameSite cookie, sent over HTTPS only when the site uses HTTPS.
- Every change needs the header `X-Requested-With`, so another website cannot act in a visitor's name.
- The server decides who the caller is from the login cookie, never from an id in the request.
- Uploads are accepted only when the content is a JPG, PNG, GIF or WebP image.

## Meaning of `Fixtures.winner_id`

| Value | Meaning |
| --- | --- |
| `NULL` | not started |
| `0` | being played |
| `-1` | draw (league matches only) |
| team id | winner |

A knock-out match that ends level needs the winner of the tie-break.

## Log

The server writes one JSON line per request, error and backup to `App_Data/logs`, one file per day (UTC), and keeps
14 days. Visitors only see an error number, such as `(Error 1a2b3c4d)`: search the log for it to find the cause.
Never log request contents: they can hold passwords and registration numbers.

`GET api/monitor/summary?hours=24` (admins only) works out p50, p95 and the slowest time of each action from these files.
It is the time inside the server, without the network. The website shows it on the **Monitoring** page.

## Cache

Actions marked `[CachedRead]` are kept in memory for one minute. Any change made through the API empties the cache.
Never use it on an action whose answer depends on who asks.

## Tests

`dotnet test SportsWeek.Tests` checks the cricket and tournament rules, passwords, tokens and image checks.

`SportsWeek.IntegrationTests/run.ps1` tests the whole API over HTTP: login and roles, a football match, a cricket
knock-out, cache, backup and private files. It publishes the API to a temporary folder and starts it with IIS Express on
its own LocalDB database, so your data is not touched.

GitHub Actions builds the API and runs both on every push.

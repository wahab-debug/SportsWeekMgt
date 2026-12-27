-- OPTIONAL, for a database that already has the SportsWeek tables. Take a backup first.
-- It only adds indexes; no row is changed or removed.

-- 1. Registration numbers used by more than one user. Fix these by hand first: step 2 fails while there are any.
SELECT registration_no, COUNT(*) AS users_with_this_number
FROM dbo.Users WHERE registration_no IS NOT NULL
GROUP BY registration_no HAVING COUNT(*) > 1;
GO

-- 2. One account per registration number.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Users_registration_no')
    CREATE UNIQUE INDEX UX_Users_registration_no ON dbo.Users (registration_no) WHERE registration_no IS NOT NULL;
GO

-- 3. Faster scoreboards and schedules.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_deliveries_fixture')
    CREATE INDEX IX_deliveries_fixture ON dbo.deliveries (fixture_id, team_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Fixtures_sessionSport')
    CREATE INDEX IX_Fixtures_sessionSport ON dbo.Fixtures (sessionSport_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Match_Events_fixture')
    CREATE INDEX IX_Match_Events_fixture ON dbo.Match_Events (fixture_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Player_team')
    CREATE INDEX IX_Player_team ON dbo.Player (team_id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Player_reg_no')
    CREATE INDEX IX_Player_reg_no ON dbo.Player (reg_no);
GO

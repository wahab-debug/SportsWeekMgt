-- Creates the SportsWeek tables in an EMPTY database (generated from Models/Model1.edmx).
-- Do not run it on a database that already has the tables.
SET QUOTED_IDENTIFIER ON;
GO


CREATE TABLE [dbo].[Comments] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NOT NULL,
    [comments] varchar(max) NULL,
    CONSTRAINT [PK_Comments] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[CricketScore] (
    [id] int IDENTITY(1,1) NOT NULL,
    [team_id] int NOT NULL,
    [score] int NOT NULL,
    [overs] float NOT NULL,
    [wickets] int NOT NULL,
    [fixture_id] int NOT NULL,
    CONSTRAINT [PK_CricketScore] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[deliveries] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NULL,
    [team_id] int NULL,
    [over_number] int NULL,
    [ball_number] int NULL,
    [striker_id] int NULL,
    [non_striker_id] int NULL,
    [bowler_id] int NULL,
    [runs_scored] int NULL,
    [extras] varchar(100) NULL,
    [extra_runs] int NULL,
    [wicket_type] varchar(100) NULL,
    [dismissed_player_id] int NULL,
    [fielder_id] int NULL,
    CONSTRAINT [PK_deliveries] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[delivery_Image] (
    [id] int IDENTITY(1,1) NOT NULL,
    [image_path] varchar(max) NULL,
    [delivery_id] int NULL,
    CONSTRAINT [PK_delivery_Image] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Fixtures] (
    [id] int IDENTITY(1,1) NOT NULL,
    [team1_id] int NULL,
    [team2_id] int NULL,
    [matchDate] datetime NULL,
    [venue] varchar(50) NOT NULL,
    [match_type] varchar(30) NULL,
    [winner_id] int NULL,
    [sessionSport_id] int NULL,
    CONSTRAINT [PK_Fixtures] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[FixturesImages] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixtures_id] int NOT NULL,
    [image_path] varchar(max) NULL,
    [image_time] datetime NULL,
    [event_id] int NULL,
    CONSTRAINT [PK_FixturesImages] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[GoalBaseScore] (
    [id] int IDENTITY(1,1) NOT NULL,
    [team_id] int NOT NULL,
    [fixture_id] int NOT NULL,
    [goals] int NOT NULL,
    CONSTRAINT [PK_GoalBaseScore] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[ManOfTheMatch] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NULL,
    [player_id] int NULL,
    [image_path] varchar(max) NULL,
    CONSTRAINT [PK_ManOfTheMatch] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Match_Events] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NULL,
    [event_time] datetime NULL,
    [event_type] varchar(50) NULL,
    [event_description] text NULL,
    [sessionSport_id] int NULL,
    [player_id] int NULL,
    [secondary_player_id] int NULL,
    [fielder_id] int NULL,
    CONSTRAINT [PK_Match_Events] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Notification] (
    [id] int IDENTITY(1,1) NOT NULL,
    [user_id] int NULL,
    [fixture_id] int NULL,
    [isRead] tinyint NULL,
    CONSTRAINT [PK_Notification] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Player] (
    [reg_no] varchar(14) NOT NULL,
    [team_id] int NOT NULL,
    [id] int IDENTITY(1,1) NOT NULL,
    CONSTRAINT [PK_Player] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[PointsBaseScore] (
    [id] int IDENTITY(1,1) NOT NULL,
    [team_id] int NOT NULL,
    [fixture_id] int NOT NULL,
    [setsWon] int NOT NULL,
    CONSTRAINT [PK_PointsBaseScore] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Rules] (
    [sport_id] int NOT NULL,
    [rule_of_game] varchar(max) NULL,
    [id] int IDENTITY(1,1) NOT NULL,
    CONSTRAINT [PK_Rules] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[scorecard] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NULL,
    [team_id] int NULL,
    [player_id] int NULL,
    [score] int NULL,
    [ball_consumed] int NULL,
    CONSTRAINT [PK_scorecard] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Sessions] (
    [id] int IDENTITY(1,1) NOT NULL,
    [name] varchar(50) NOT NULL,
    [start_date] date NULL,
    [end_date] date NULL,
    CONSTRAINT [PK_Sessions] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[SessionSports] (
    [id] int IDENTITY(1,1) NOT NULL,
    [session_id] int NULL,
    [sports_id] int NULL,
    [managed_by] int NULL,
    [no_of_teams] int NULL,
    CONSTRAINT [PK_SessionSports] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Sports] (
    [id] int IDENTITY(1,1) NOT NULL,
    [game] varchar(30) NULL,
    [game_type] varchar(30) NULL,
    [scoring_type] varchar(30) NULL,
    CONSTRAINT [PK_Sports] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Student] (
    [reg_no] varchar(14) NOT NULL,
    [name] varchar(50) NULL,
    [discipline] varchar(10) NULL,
    [semeno] int NULL,
    [section] char(1) NULL,
    [gender] char(1) NULL,
    CONSTRAINT [PK_Student] PRIMARY KEY ([reg_no])
);

CREATE TABLE [dbo].[Teams] (
    [teamid] int IDENTITY(1,1) NOT NULL,
    [Tname] varchar(50) NOT NULL,
    [className] varchar(20) NOT NULL,
    [session_id] int NOT NULL,
    [captain_id] int NULL,
    [sport_id] int NOT NULL,
    [image_path] varchar(max) NULL,
    [teamStatus] tinyint NOT NULL,
    [teamGender] char(1) NULL,
    CONSTRAINT [PK_Teams] PRIMARY KEY ([teamid])
);

CREATE TABLE [dbo].[TurnBaseGames] (
    [id] int IDENTITY(1,1) NOT NULL,
    [fixture_id] int NOT NULL,
    [team_id] int NULL,
    [player_id] int NULL,
    [rating_adjustment] int NULL,
    CONSTRAINT [PK_TurnBaseGames] PRIMARY KEY ([id])
);

CREATE TABLE [dbo].[Users] (
    [id] int IDENTITY(1,1) NOT NULL,
    [name] varchar(100) NULL,
    [registration_no] varchar(30) NULL,
    [password] varchar(100) NULL,
    [role] varchar(20) NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([id])
);

ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK__deliverie__bowle__7FB5F314] FOREIGN KEY ([bowler_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK__deliverie__dismi__00AA174D] FOREIGN KEY ([dismissed_player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK__deliverie__fixtu__7CD98669] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK__deliverie__non_s__7EC1CEDB] FOREIGN KEY ([non_striker_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK__deliverie__strik__7DCDAAA2] FOREIGN KEY ([striker_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[Match_Events] ADD CONSTRAINT [FK__Match_Eve__fixtu__42ACE4D4] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[Match_Events] ADD CONSTRAINT [FK__Match_Eve__playe__43A1090D] FOREIGN KEY ([player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[Match_Events] ADD CONSTRAINT [FK__Match_Eve__secon__44952D46] FOREIGN KEY ([secondary_player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[Match_Events] ADD CONSTRAINT [FK__Match_Eve__sessi__4589517F] FOREIGN KEY ([sessionSport_id]) REFERENCES [dbo].[SessionSports] ([id]);
ALTER TABLE [dbo].[Comments] ADD CONSTRAINT [FK_Comments_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[CricketScore] ADD CONSTRAINT [FK_CricketScore_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[CricketScore] ADD CONSTRAINT [FK_CricketScore_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[deliveries] ADD CONSTRAINT [FK_deliveries_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[delivery_Image] ADD CONSTRAINT [FK_delivery_Image_deliveries] FOREIGN KEY ([delivery_id]) REFERENCES [dbo].[deliveries] ([id]);
ALTER TABLE [dbo].[Fixtures] ADD CONSTRAINT [FK_Fixtures_SessionSports] FOREIGN KEY ([sessionSport_id]) REFERENCES [dbo].[SessionSports] ([id]);
ALTER TABLE [dbo].[Fixtures] ADD CONSTRAINT [FK_Fixtures_Teams] FOREIGN KEY ([team1_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[Fixtures] ADD CONSTRAINT [FK_Fixtures_Teams1] FOREIGN KEY ([team2_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[FixturesImages] ADD CONSTRAINT [FK_FixturesImages_Fixtures] FOREIGN KEY ([fixtures_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[FixturesImages] ADD CONSTRAINT [FK_FixturesImages_Match_Events] FOREIGN KEY ([event_id]) REFERENCES [dbo].[Match_Events] ([id]);
ALTER TABLE [dbo].[GoalBaseScore] ADD CONSTRAINT [FK_GoalBaseScore_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[GoalBaseScore] ADD CONSTRAINT [FK_GoalBaseScore_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[ManOfTheMatch] ADD CONSTRAINT [FK_ManOfTheMatch_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[ManOfTheMatch] ADD CONSTRAINT [FK_ManOfTheMatch_Player] FOREIGN KEY ([player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[Match_Events] ADD CONSTRAINT [FK_Match_Events_Player] FOREIGN KEY ([fielder_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[Notification] ADD CONSTRAINT [FK_Notification_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[Notification] ADD CONSTRAINT [FK_Notification_Users] FOREIGN KEY ([user_id]) REFERENCES [dbo].[Users] ([id]);
ALTER TABLE [dbo].[Player] ADD CONSTRAINT [FK_Player_Student] FOREIGN KEY ([reg_no]) REFERENCES [dbo].[Student] ([reg_no]);
ALTER TABLE [dbo].[Player] ADD CONSTRAINT [FK_Player_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[PointsBaseScore] ADD CONSTRAINT [FK_PointsBaseScore_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[PointsBaseScore] ADD CONSTRAINT [FK_PointsBaseScore_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[Rules] ADD CONSTRAINT [FK_Rules_Sports] FOREIGN KEY ([sport_id]) REFERENCES [dbo].[Sports] ([id]);
ALTER TABLE [dbo].[scorecard] ADD CONSTRAINT [FK_scorecard_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[scorecard] ADD CONSTRAINT [FK_scorecard_Player] FOREIGN KEY ([player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[scorecard] ADD CONSTRAINT [FK_scorecard_Teams] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);
ALTER TABLE [dbo].[SessionSports] ADD CONSTRAINT [FK_SessionSports_Sessions] FOREIGN KEY ([session_id]) REFERENCES [dbo].[Sessions] ([id]);
ALTER TABLE [dbo].[SessionSports] ADD CONSTRAINT [FK_SessionSports_Sports] FOREIGN KEY ([sports_id]) REFERENCES [dbo].[Sports] ([id]);
ALTER TABLE [dbo].[SessionSports] ADD CONSTRAINT [FK_SessionSports_Users] FOREIGN KEY ([managed_by]) REFERENCES [dbo].[Users] ([id]);
ALTER TABLE [dbo].[Teams] ADD CONSTRAINT [FK_Teams_Sessions] FOREIGN KEY ([session_id]) REFERENCES [dbo].[Sessions] ([id]);
ALTER TABLE [dbo].[Teams] ADD CONSTRAINT [FK_Teams_Sports] FOREIGN KEY ([sport_id]) REFERENCES [dbo].[Sports] ([id]);
ALTER TABLE [dbo].[Teams] ADD CONSTRAINT [FK_Teams_Users] FOREIGN KEY ([captain_id]) REFERENCES [dbo].[Users] ([id]);
ALTER TABLE [dbo].[TurnBaseGames] ADD CONSTRAINT [FK_TurnBaseGames_Fixtures] FOREIGN KEY ([fixture_id]) REFERENCES [dbo].[Fixtures] ([id]);
ALTER TABLE [dbo].[TurnBaseGames] ADD CONSTRAINT [FK_TurnBaseGames_Player] FOREIGN KEY ([player_id]) REFERENCES [dbo].[Player] ([id]);
ALTER TABLE [dbo].[TurnBaseGames] ADD CONSTRAINT [FK_TurnBaseGames_Teams2] FOREIGN KEY ([team_id]) REFERENCES [dbo].[Teams] ([teamid]);

CREATE UNIQUE INDEX [UX_Users_registration_no] ON [dbo].[Users] ([registration_no]) WHERE [registration_no] IS NOT NULL;
CREATE INDEX [IX_deliveries_fixture] ON [dbo].[deliveries] ([fixture_id], [team_id]);
CREATE INDEX [IX_Fixtures_sessionSport] ON [dbo].[Fixtures] ([sessionSport_id]);
CREATE INDEX [IX_Match_Events_fixture] ON [dbo].[Match_Events] ([fixture_id]);
CREATE INDEX [IX_Player_team] ON [dbo].[Player] ([team_id]);
CREATE INDEX [IX_Player_reg_no] ON [dbo].[Player] ([reg_no]);

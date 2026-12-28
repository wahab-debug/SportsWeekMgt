-- Data for the integration tests. run.ps1 puts it in its own database, never in yours.
SET NOCOUNT ON;
INSERT Sessions (name, start_date, end_date) VALUES ('Test session', DATEADD(day, 20, GETDATE()), DATEADD(day, 30, GETDATE()));
INSERT Sports (game, game_type, scoring_type) VALUES ('Cricket', 'Outdoor', 'Cricket'), ('Football', 'Outdoor', 'goalbase');
INSERT Users (name, registration_no, password, role) VALUES
  ('Admin', 'admin', 'test-password', 'Admin'), ('Manager 1', 'mod1', 'test-password', 'Mod'), ('Manager 2', 'mod2', 'test-password', 'Mod');
DECLARE @i int = 1;
WHILE @i <= 60
BEGIN
  DECLARE @regNo varchar(50) = CONCAT('2021-Arid-', RIGHT(CONCAT('000', @i), 4));
  INSERT Student (reg_no, name, discipline, semeno, section, gender) VALUES (@regNo, CONCAT('Student ', @i), 'BSCS', 8, 'A', 'M');
  IF @i <= 10 INSERT Users (name, registration_no, password, role) VALUES (CONCAT('Student ', @i), @regNo, 'test-password', 'User');
  SET @i += 1;
END;

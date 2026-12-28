# Publishes the API to a temporary folder, starts it with IIS Express on a new test database and runs the tests.
# Needs Visual Studio with IIS Express and SQL Server LocalDB. Your own database and pictures are not touched:
# everything happens in the database SportsWeekIntegrationTests, which is made again on every run.
param([int]$Port = 8099)
$ErrorActionPreference = 'Stop'

$database = 'SportsWeekIntegrationTests'
$repository = Split-Path $PSScriptRoot
$site = Join-Path ([IO.Path]::GetTempPath()) 'SportsWeekIntegrationTests'

function Stop-OnError($step) {
    if ($LASTEXITCODE -ne 0) { throw "$step failed." }
}

function Invoke-Sql($databaseName, $script) {
    $connection = New-Object System.Data.SqlClient.SqlConnection "Server=(localdb)\MSSQLLocalDB;Database=$databaseName;Integrated Security=True;Connect Timeout=60;Pooling=False"
    $connection.Open()
    try {
        foreach ($batch in [regex]::Split($script, '(?im)^\s*GO\s*$')) {
            if (-not $batch.Trim()) { continue }
            $command = $connection.CreateCommand()
            $command.CommandText = $batch
            $command.CommandTimeout = 120
            [void]$command.ExecuteNonQuery()
        }
    }
    finally {
        $connection.Close()
    }
}

Write-Host 'Creating the test database...'
sqllocaldb start MSSQLLocalDB
Stop-OnError 'Starting LocalDB'
Invoke-Sql 'master' "IF DB_ID('$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database] END; CREATE DATABASE [$database]"
Invoke-Sql $database (Get-Content "$repository\Database\schema.sql" -Raw)
Invoke-Sql $database (Get-Content "$PSScriptRoot\seed.sql" -Raw)

Write-Host 'Publishing the API...'
if (Test-Path $site) { Remove-Item $site -Recurse -Force }
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1
& $msbuild "$repository\SportsWeek\SportsWeek.csproj" /p:Configuration=Release /p:VisualStudioVersion=17.0 /p:DeployOnBuild=true /p:WebPublishMethod=FileSystem /p:DeployDefaultTarget=WebPublish "/p:publishUrl=$site" /v:m /nologo
Stop-OnError 'Publishing'
# Stands in for the website, which is built from its own repository.
Set-Content "$site\index.html" '<!doctype html><title>Test</title><app-root></app-root>'

# These come before the settings in Web.config and Secrets.config.
$env:SPORTSWEEK_SqlConnectionString = "Server=(localdb)\MSSQLLocalDB;Database=$database;Integrated Security=True"
$env:SPORTSWEEK_JwtSecret = [Guid]::NewGuid().ToString('N')
$env:SPORTSWEEK_LoginsPerMinute = '1000'
$env:SPORTSWEEK_RequestsPerMinute = '10000'
$env:SPORTSWEEK_TEST_URL = "http://localhost:$Port"

Write-Host 'Starting IIS Express...'
$server = Start-Process "$env:ProgramFiles\IIS Express\iisexpress.exe" "/path:`"$site`" /port:$Port /systray:false" -PassThru -WindowStyle Hidden
try {
    $ready = $false
    for ($i = 0; $i -lt 60 -and -not $ready; $i++) {
        if ($server.HasExited) { throw 'IIS Express stopped.' }
        try { $ready = (Invoke-WebRequest "$env:SPORTSWEEK_TEST_URL/api/session/sessionList" -UseBasicParsing -TimeoutSec 60).StatusCode -eq 200 }
        catch { Start-Sleep -Seconds 1 }
    }
    if ($ready) {
        dotnet test $PSScriptRoot
        $failed = $LASTEXITCODE -ne 0
    }
    else {
        Write-Host 'The API did not start.'
        $failed = $true
    }
    if ($failed) {
        Write-Host 'Errors in the log of the server:'
        Get-ChildItem "$site\App_Data\logs" -Filter *.jsonl -ErrorAction SilentlyContinue | Get-Content | Select-String '"level":"error"' | Select-Object -Last 20
    }
}
finally {
    if (-not $server.HasExited) { Stop-Process -Id $server.Id }
}
if ($failed) { throw 'The integration tests failed.' }

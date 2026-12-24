# Built by Junaid Malik · Simam Digital
# Creates Simam Hire's own SQL Server LocalDB instance, "SimamHire". RUN THIS YOURSELF, once per machine.
#
# What it does:
#   - creates the named instance SimamHire if it does not exist yet (sqllocaldb create, without -s);
#   - nothing else. It never starts, stops, deletes or changes any other LocalDB instance, and never touches
#     (localdb)\MSSQLLocalDB, which other products on this machine use.
#
# The database itself (SimamHire) is created by the web app on first run in Development: EF Core migrations build the
# schema and install the T-SQL functions and stored procedures, then the demo data is seeded. The first connection
# starts the instance automatically.
[CmdletBinding()]
param(
    [string]$Instance = 'SimamHire'
)
$ErrorActionPreference = 'Stop'

if (-not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) {
    throw 'sqllocaldb was not found. Install SQL Server Express LocalDB (it comes with the Visual Studio data workload).'
}

$existing = sqllocaldb info | ForEach-Object { $_.Trim() }
if ($existing -contains $Instance) {
    Write-Host "LocalDB instance '$Instance' already exists. Nothing to do."
}
else {
    sqllocaldb create $Instance | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "sqllocaldb create $Instance failed (exit $LASTEXITCODE)." }
    Write-Host "Created LocalDB instance '$Instance'. It starts on the first connection."
}

Write-Host ''
Write-Host 'Next:'
Write-Host '  dotnet run --project src/Simam.Hire.Web          # migrates, installs procedures, seeds demo data'
Write-Host '  dotnet test --solution Simam.Hire.slnx           # integration tests use a throwaway database on this instance'

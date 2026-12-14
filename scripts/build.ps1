$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
dotnet restore "execution-plane\EodbFactory.slnx"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet build "execution-plane\EodbFactory.slnx" --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet test "execution-plane\EodbFactory.slnx" --no-build
exit $LASTEXITCODE

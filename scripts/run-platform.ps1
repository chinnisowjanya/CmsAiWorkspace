$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
dotnet run --project "execution-plane\platform-api\EodbFactory.Api.csproj" --urls "http://localhost:5088"

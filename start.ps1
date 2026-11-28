$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet run --project School.Web --urls http://localhost:5080

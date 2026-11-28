$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:Database__Provider = 'SqlServer'
try {
    dotnet run --project School.Web --urls http://localhost:5080
}
finally {
    Remove-Item Env:Database__Provider -ErrorAction SilentlyContinue
}

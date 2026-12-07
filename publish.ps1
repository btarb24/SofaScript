# Builds a folder that runs on any Windows PC: copy the whole folder and run SofaScript.exe.
#   .\publish.ps1                 needs the .NET 11 Desktop + ASP.NET Core runtimes on the target PC
#   .\publish.ps1 -SelfContained  bundles .NET (bigger folder, nothing to install)
param(
    [string]$Output = (Join-Path $PSScriptRoot 'publish'),
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
$arguments = @('publish', (Join-Path $PSScriptRoot 'src\SofaScript'), '-c', 'Release', '-o', $Output)
if ($SelfContained) {
    $arguments += @('-r', 'win-x64', '--self-contained')
}

if (Test-Path $Output) {
    Remove-Item -Recurse -Force $Output
}

dotnet @arguments
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Published to $Output. Copy that whole folder to the laptop and run SofaScript.exe."

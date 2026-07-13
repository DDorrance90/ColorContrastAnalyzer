<#
.SYNOPSIS
  Build the Color Contrast Analyzer installer locally (what release.yml does in CI).

.EXAMPLE
  .\scripts\build-installer.ps1                 # version 1.0.0
  .\scripts\build-installer.ps1 -Version 1.2.0
  .\scripts\build-installer.ps1 -Version 1.2.0 -SkipTests -Zip

.NOTES
  Requires: .NET 8 SDK and Inno Setup 6 (winget install -e --id JRSoftware.InnoSetup).
#>
[CmdletBinding()]
param(
    [string]$Version = "1.0.0",
    [switch]$SkipTests,
    [switch]$Zip   # also produce the portable zip
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    # Locate ISCC.exe (Inno Setup compiler): PATH first, then default install dirs.
    $iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
    if (-not $iscc) {
        $candidates = @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        )
        $iscc = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    }
    if (-not $iscc) {
        throw "Inno Setup not found. Install it with:  winget install -e --id JRSoftware.InnoSetup"
    }

    if (-not $SkipTests) {
        Write-Host "==> Running tests" -ForegroundColor Cyan
        dotnet test ColorContrastAnalyzer.sln -c Release
        if ($LASTEXITCODE -ne 0) { throw "Tests failed - aborting build." }
    }

    Write-Host "==> Publishing v$Version (self-contained, single file)" -ForegroundColor Cyan
    if (Test-Path publish) { Remove-Item publish -Recurse -Force }
    dotnet publish ColorContrastAnalyzer/ColorContrastAnalyzer.csproj `
        -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
        -p:Version=$Version -o publish
    if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

    Write-Host "==> Compiling installer" -ForegroundColor Cyan
    & $iscc /DAppVersion=$Version installer\setup.iss
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compile failed." }

    if ($Zip) {
        Write-Host "==> Packaging portable zip" -ForegroundColor Cyan
        $zipName = "ColorContrastAnalyzer-$Version-win-x64-portable.zip"
        if (Test-Path $zipName) { Remove-Item $zipName -Force }
        Compress-Archive -Path publish/* -DestinationPath $zipName
        Write-Host "    $zipName"
    }

    $setup = Get-Item "installer\Output\ColorContrastAnalyzer-$Version-setup.exe"
    Write-Host ""
    Write-Host "Done: $($setup.FullName) ($([math]::Round($setup.Length / 1MB, 1)) MB)" -ForegroundColor Green
}
finally {
    Pop-Location
}

<#
  FORGE X — build / test / publish helper.

  Examples:
    .\build.ps1                     # debug build of the WPF app
    .\build.ps1 -Test               # build, then run the offline test harness
    .\build.ps1 -Run                # build and launch (preview mode, no login needed)
    .\build.ps1 -Publish            # framework-dependent win-x64 publish + staged engine
    .\build.ps1 -Publish -SelfContained -SkipTests

  Requirements: .NET 10 SDK. If the SDK is not on PATH, either install it or
  point DOTNET_ROOT at the SDK folder (e.g. %LOCALAPPDATA%\Microsoft\dotnet).
#>
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [switch]$Test,
    [switch]$SkipTests,
    [switch]$Run,
    [switch]$Publish,
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Resolve-Path (Join-Path $here "..\..")
$appProj = Join-Path $here "ForgeX.csproj"
$testProj = Join-Path $here "..\ForgeX.Tests\ForgeX.Tests.csproj"
$engineExe = Join-Path $repoRoot "forge-shell\forge-shell.exe"

function Resolve-Dotnet {
    $candidates = @()
    if ($env:DOTNET_ROOT) { $candidates += (Join-Path $env:DOTNET_ROOT "dotnet.exe") }
    $candidates += (Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe")
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }

    $fallback = $null
    foreach ($c in $candidates) {
        if (-not (Test-Path $c)) { continue }
        if (-not $fallback) { $fallback = $c }
        $sdks = & $c --list-sdks 2>$null
        if ($sdks -match "^10\.") {
            $env:DOTNET_ROOT = Split-Path -Parent $c
            return $c
        }
    }
    if ($fallback) { return $fallback }
    throw "dotnet was not found. Install the .NET 10 SDK or set DOTNET_ROOT."
}

$dotnet = Resolve-Dotnet
$version = & $dotnet --version 2>$null
Write-Host "dotnet $version ($dotnet)"
if (-not $version -or -not $version.StartsWith("10.")) {
    throw "The .NET 10 SDK is required (found '$version'). Set DOTNET_ROOT or install the SDK."
}

if (-not (Test-Path $engineExe)) {
    Write-Warning "forge-shell.exe not found at $engineExe. Engine features will report 'unavailable'."
}

Write-Host "`n== build ($Configuration) =="
& $dotnet build $appProj -c $Configuration -v q
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

if ($Test -and -not $SkipTests) {
    Write-Host "`n== tests =="
    & $dotnet run --project $testProj -c $Configuration -v q
    if ($LASTEXITCODE -ne 0) { throw "Tests failed." }
}

if ($Publish) {
    Write-Host "`n== publish (win-x64) =="
    $out = Join-Path $here "publish"
    $pubArgs = @("publish", $appProj, "-c", "Release", "-r", "win-x64", "-o", $out, "-v", "q")
    if ($SelfContained) { $pubArgs += "--self-contained=true" } else { $pubArgs += "--self-contained=false" }
    & $dotnet @pubArgs
    if ($LASTEXITCODE -ne 0) { throw "Publish failed." }
    if (Test-Path $engineExe) {
        Copy-Item $engineExe (Join-Path $out "forge-shell.exe") -Force
        # forge-shell.exe links delay-loaded Ultralight/AppCore DLLs; without them the
        # Windows loader fails before the engine can answer a single command.
        $engineDeps = @("AppCore.dll", "Ultralight.dll", "UltralightCore.dll", "WebCore.dll")
        foreach ($dep in $engineDeps) {
            $src = Join-Path $repoRoot "forge-shell\$dep"
            if (-not (Test-Path $src)) { throw "Engine dependency missing: $src" }
            Copy-Item $src (Join-Path $out $dep) -Force
        }
        Write-Host "Staged forge-shell.exe + $($engineDeps.Count) engine DLLs next to ForgeX.exe."
    }
    Write-Host "Output: $out"
}

if ($Run) {
    $exe = Join-Path $here "bin\$Configuration\net10.0-windows\ForgeX.exe"
    if (-not (Test-Path $exe)) { throw "ForgeX.exe not built at $exe." }
    if ($env:DOTNET_ROOT) { Write-Host "DOTNET_ROOT=$env:DOTNET_ROOT" }
    Write-Host "Launching $exe --preview"
    Start-Process -FilePath $exe -ArgumentList "--preview"
}

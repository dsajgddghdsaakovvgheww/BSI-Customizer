[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Qt5Prefix,
    [Parameter(Mandatory)][string]$Qt6Prefix,
    [Parameter(Mandatory)][string]$BuildRoot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Generator = 'Visual Studio 17 2022',
    [string]$Toolset = 'v143'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repo = Split-Path $PSScriptRoot -Parent
$BuildRoot = [IO.Path]::GetFullPath($BuildRoot)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $OutputDirectory) -and @(Get-ChildItem -LiteralPath $OutputDirectory -Force).Count) {
    throw 'Use a new/empty shader bundle output directory; existing files are never deleted.'
}
New-Item -ItemType Directory -Force -Path $BuildRoot, $OutputDirectory | Out-Null
$oldPath = $env:PATH
try {
    # These are BUILD baselines, not an exhaustive list of player runtimes.
    # Newer same-major players still undergo full imported-symbol/provider checks.
    foreach ($entry in @(@{Major = 5; Prefix = $Qt5Prefix; Baseline = '5.15.2'}, @{Major = 6; Prefix = $Qt6Prefix; Baseline = '6.2.4'})) {
        $prefix = (Resolve-Path -LiteralPath $entry.Prefix).Path
        $qmake = Join-Path $prefix 'bin/qmake.exe'
        $version = (& $qmake -query QT_VERSION).Trim()
        if ($LASTEXITCODE -ne 0 -or $version -notmatch "^$($entry.Major)\.\d{1,3}\.\d{1,3}$") {
            throw "Invalid Qt $($entry.Major) SDK: $prefix"
        }
        if ($version -ne $entry.Baseline) {
            throw "Release coverage requires the actual Qt $($entry.Baseline) build baseline, not $version. Never relabel a DLL or replace a player's runtime."
        }
        $build = Join-Path $BuildRoot "qt-$version"
        $sdkVersion = [Version]$version
        $packedVersion = ($sdkVersion.Major -shl 16) -bor ($sdkVersion.Minor -shl 8) -bor $sdkVersion.Build
        # The app's SDK is also installed. Isolate BOTH target components and
        # host moc/rcc tools: Qt6_DIR alone still allowed 6.8 CoreTools into 6.2.
        $env:PATH = (Join-Path $prefix 'bin') + ';' + $oldPath
        $sdkArguments = @("-DCMAKE_PREFIX_PATH=$prefix", "-DBSI_SHADERS_EXPECT_QT_VERSION=$packedVersion")
        if ($entry.Major -eq 6) {
            $sdkArguments += "-DQT_HOST_PATH=$prefix"
            $sdkArguments += "-DQt6CoreTools_DIR=$prefix/lib/cmake/Qt6CoreTools"
        }
        # Do not inherit a moving VS 2026 generator: its STL removed stdext
        # iterators used by the genuine older Qt SDK headers. No SDK edits.
        cmake -S (Join-Path $repo 'src/shaders') -B $build -G $Generator -A x64 -T $Toolset @sdkArguments `
            "-DBSI_SHADERS_QT_MAJOR=$($entry.Major)" "-DQt$($entry.Major)_DIR=$prefix/lib/cmake/Qt$($entry.Major)" `
            '-DBSI_SHADERS_BUILD_TESTS=ON' '-DBSI_TEST_NATIVE_SETTINGS=ON' '-DBSI_TEST_VULKAN=OFF'
        if ($LASTEXITCODE -ne 0) { throw "Cannot configure Qt $version shader module" }
        # A compile failure must say WHICH file and line. The Actions log host is not
        # readable through every API client, and an annotation keeps only the tail of
        # the output, so the compiler error itself was previously lost behind
        # "Cannot build Qt X shader module". Republish the error lines the way the
        # release build already does for the portable EXE.
        $buildLog = Join-Path $BuildRoot "qt-$version-build.log"
        cmake --build $build --config Release --parallel 2>&1 | Tee-Object -FilePath $buildLog
        $buildExit = $LASTEXITCODE
        if ($buildExit -ne 0) {
            $errors = Select-String -Path $buildLog -Pattern ': (error|fatal error) [A-Z]+[0-9]+' -Context 0, 1
            $published = 0
            foreach ($hit in $errors) {
                if ($published -ge 25) { break }
                $text = $hit.Line.Trim()
                if ($hit.Context.PostContext.Count -gt 0) { $text += ' ' + ($hit.Context.PostContext -join ' ') }
                $text = $text -replace '%', '%25' -replace "`r", ' ' -replace "`n", ' '
                if ($text.Length -gt 400) { $text = $text.Substring(0, 400) }
                Write-Host "::error::$text"
                $published++
            }
            if ($published -eq 0) {
                # Link errors and generator failures carry no compiler error line.
                $tail = (Get-Content -Path $buildLog -Tail 40) -join ' '
                $tail = $tail -replace '%', '%25' -replace "`r", ' ' -replace "`n", ' '
                if ($tail.Length -gt 1800) { $tail = $tail.Substring($tail.Length - 1800) }
                Write-Host "::error::the Qt $version shader module failed to build without a compiler error line: $tail"
            }
            throw "Cannot build Qt $version shader module"
        }
        # Only this SDK is first on PATH, not another Qt major. Package checking
        # reads actual imports/exports/fixed versions; no arbitrary DLL is loaded.
        $env:PATH = (Join-Path $prefix 'bin') + ';' + $oldPath
        # Surface the failing CTest assertion in the check annotation. A bare
        # ctest run only reaches the Actions log host, which some API clients
        # cannot read, so a real failure looked like a one-line "tests failed".
        python (Join-Path $repo 'tests/shaders/run_ci_tests.py') --test-dir $build -C Release --output-on-failure --timeout 60
        if ($LASTEXITCODE -ne 0) { throw "Qt $version shader/package/recovery/DirectX tests failed" }
        $out = Join-Path $OutputDirectory "qt-$version"
        New-Item -ItemType Directory -Path $out | Out-Null
        foreach ($name in @('BSIShaders.dll', 'GraphicsDegrader.dll', 'qmldir')) {
            Copy-Item -LiteralPath (Join-Path $build "module/BSIShaders/$name") -Destination (Join-Path $out $name)
        }
        Write-Host "Verified regular shader payload: Qt $version build baseline / public-v1 / x64 / release / MSVC"
    }
} finally { $env:PATH = $oldPath }

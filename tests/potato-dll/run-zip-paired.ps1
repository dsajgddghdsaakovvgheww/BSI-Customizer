param(
    [Parameter(Mandatory=$true)][string]$WorkspaceZip,
    [Parameter(Mandatory=$true)][string]$Prepared,
    [Parameter(Mandatory=$true)][string]$Build,
    [Parameter(Mandatory=$true)][string]$Results,
    [string]$CaseName,
    [switch]$ExplicitlyAllowOriginalDll
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Set-StrictMode -Version Latest
function Require([bool]$Okay,[string]$Message) {
    if (-not $Okay) {
        Write-Output ('::error title=Potato paired prerequisite::' + $Message)
        throw $Message
    }
}
function Write-BoundedEvidence([string]$Title,[object]$Data) {
    $compact = ConvertTo-Json -InputObject $Data -Compress -Depth 6
    if ($compact.Length -gt 3600) { throw 'Sanitized ZIP-probe evidence exceeds reporting budget' }
    Write-Output ('::notice title=' + $Title + '::' + $compact)
}
if (-not $ExplicitlyAllowOriginalDll) { throw 'Exact ZIP execution requires explicit offline opt-in' }
$zipHash = '347bd3e2878623c096de2641be29908e046b37596db343e291fb8b39ef184e2e'
$dllHash = 'a18040d4ddb579863237ebc234f0686a6c4df053df923d6830596e3e60fc045a'
Require ((Get-FileHash -LiteralPath $WorkspaceZip -Algorithm SHA256).Hash.ToLowerInvariant() -eq $zipHash) 'Local potato.zip bytes differ from the reviewed workspace archive'
Write-Output '::notice title=Potato paired progress::exact workspace ZIP hash verified'
$preparedManifest = Get-Content (Join-Path $Prepared 'manifest.json') -Raw | ConvertFrom-Json
Require ($preparedManifest.mesaArchiveSha256 -eq '19c74aad7b09e682473b8de4c35b47e6498de97b71cae5511a231b8eb02f2b22') 'Wrong pinned Mesa software provider'
Write-Output '::notice title=Potato paired progress::pinned Mesa manifest verified'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($WorkspaceZip)
try {
    $entry = $archive.GetEntry('version.dll')
    Require ($null -ne $entry -and $entry.Length -eq 484864) 'Exact ZIP version.dll member is missing or has a different size'
    $input = $entry.Open()
    $buffer = [System.IO.MemoryStream]::new()
    try { $input.CopyTo($buffer); $entryBytes = $buffer.ToArray() }
    finally { $input.Dispose(); $buffer.Dispose() }
} finally { $archive.Dispose() }
$entryHash = [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($entryBytes)).ToLowerInvariant()
Require ($entryHash -eq $dllHash) 'Extracted version.dll bytes do not match the reviewed member'
Write-Output '::notice title=Potato paired progress::exact version.dll member hash verified in memory'
New-Item -ItemType Directory -Path $Results -Force | Out-Null
$root = Join-Path $Prepared 'exact-zip-recipients'
New-Item -ItemType Directory -Path $root -Force | Out-Null
$versionDir = Join-Path $root 'zip-original'
$degraderDir = Join-Path $root 'production-degrader'
New-Item -ItemType Directory -Path $versionDir,$degraderDir -Force | Out-Null
$versionHost = Join-Path $versionDir 'PotatoProbe.exe'
$degraderHost = Join-Path $degraderDir 'PotatoProbe.exe'
Copy-Item (Join-Path $Build 'Release/potato-probe-version.exe') $versionHost
Copy-Item (Join-Path $Build 'Release/potato-probe-control.exe') $degraderHost
$originalPath = Join-Path $versionDir 'BsiPotatoOriginal.dll'
[System.IO.File]::WriteAllBytes($originalPath,$entryBytes)
Require ((Get-FileHash -LiteralPath $originalPath -Algorithm SHA256).Hash.ToLowerInvariant() -eq $dllHash) 'Staged original DLL changed during write'
$companionPath = Join-Path $degraderDir 'GraphicsDegrader.dll'
Copy-Item (Join-Path $Build 'Release/GraphicsDegrader.dll') $companionPath
$probeDirs = @($versionDir,$degraderDir)
foreach ($dir in $probeDirs) {
    foreach ($entry in $preparedManifest.mesaDlls) {
        $source = Join-Path $preparedManifest.mesaProviderDirectory $entry.name
        Require ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant() -eq $entry.sha256) 'Pinned Mesa member changed'
        Copy-Item -LiteralPath $source -Destination (Join-Path $dir $entry.name)
    }
}
Write-Output '::notice title=Potato paired progress::test hosts and pinned Mesa DLL set staged'
$profiles = @(Get-NetFirewallProfile | Select-Object Name,Enabled)
$rules = @()
$rows = @()
try {
    Set-NetFirewallProfile -Profile Domain,Private,Public -Enabled True
    Require (@(Get-NetFirewallProfile | Where-Object { $_.Enabled -ne 'True' }).Count -eq 0) 'Firewall unavailable; exact ZIP DLL NOT executed'
    foreach ($program in @($versionHost,$degraderHost)) {
        $name = 'BSI-Potato-Zip-Probe-' + [guid]::NewGuid().ToString('N')
        New-NetFirewallRule -Name $name -DisplayName $name -Direction Outbound -Program $program -Action Block -Profile Any -Enabled True | Out-Null
        $rules += $name
        $rule = Get-NetFirewallRule -Name $name
        $app = $rule | Get-NetFirewallApplicationFilter
        Require ($rule.Enabled -eq 'True' -and $rule.Action -eq 'Block' -and $rule.Direction -eq 'Outbound' -and $app.Program -eq $program) 'Exact per-image outbound block could not be verified'
    }
    Write-Output '::notice title=Potato paired progress::per-image outbound blocks verified'
    $env:BSI_POTATO_PROBE_APPROVED = '1'
    $cases = @(
        @{ Name='zip-original-texture'; Program=$versionHost; Launcher=$degraderHost; Mode='texture'; Type='original' },
        @{ Name='production-texture'; Program=$degraderHost; Launcher=$degraderHost; Mode='degrader-texture'; Type='production' },
        @{ Name='zip-original-sampler'; Program=$versionHost; Launcher=$degraderHost; Mode='sampler'; Type='original' },
        @{ Name='production-sampler'; Program=$degraderHost; Launcher=$degraderHost; Mode='degrader-sampler'; Type='production' }
    )
    if ($CaseName) {
        $cases = @($cases | Where-Object { $_.Name -eq $CaseName })
        Require ($cases.Count -eq 1) 'Unknown paired case selector'
    }
    foreach ($case in $cases) {
        $report = Join-Path $Results ($case.Name + '.json')
        $launchReport = $report + '.launch.json'
        Write-Output ('::notice title=Potato paired case::starting ' + $case.Name)
        $launcherProcess = $null
        try {
            $arguments = @('--launch', ('"' + $case.Program + '"'), ('"' + $report + '"'), $case.Mode)
            $launcherProcess = Start-Process -FilePath $case.Launcher -ArgumentList $arguments -PassThru -NoNewWindow
            $completed = $launcherProcess.WaitForExit(60000)
            if (-not $completed) { $launcherProcess.Kill(); $launcherProcess.WaitForExit(); $exit = 124 }
            else { $exit = $launcherProcess.ExitCode }
        } catch {
            Write-Output ('::error title=Potato launcher failure::' + $case.Name + ' threw ' + $_.Exception.GetType().Name)
            $exit = 125
        } finally {
            if ($null -ne $launcherProcess) { $launcherProcess.Dispose() }
        }
        Write-Output ('::notice title=Potato paired case::launcher exit ' + $case.Name + ' = ' + $exit)
        Require ((Test-Path -LiteralPath $report -PathType Leaf) -and (Get-Item -LiteralPath $report).Length -le 8192) 'Child did not return a bounded JSON report'
        Require ((Test-Path -LiteralPath $launchReport -PathType Leaf) -and (Get-Item -LiteralPath $launchReport).Length -le 1024) 'Contained launcher report missing'
        $launch = Get-Content -LiteralPath $launchReport -Raw | ConvertFrom-Json
        Require ($launch.createdSuspended -eq $true -and $launch.containedBeforeResume -eq $true -and $launch.processLimit -eq 1 -and $launch.timeout -eq $false) 'Host was not suspended, contained, and completed within the bound'
        $data = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
        if ($case.Type -eq 'original') {
            Require ($data.kind -eq 'original-supplied-DLL-WGL-software-probe') 'Unexpected original ZIP probe schema'
            $bound = $case.Mode -eq 'sampler'
            Write-BoundedEvidence 'Potato paired observed original probe' ([ordered]@{ case=$case.Name; exit=$exit; kind=$data.kind; importLoaded=[bool]$data.importLoaded; anchorCalled=[bool]$data.anchorCalled; softwareRenderer=[bool]$data.softwareRenderer; depthTestEnabled=[bool]$data.depthTestEnabled; parametersPersistAfterDraw=[bool]$data.parametersPersistAfterDraw; pixelsChanged=[bool]$data.pixelsChanged; drawMutationAfterSwap=[bool]$data.drawMutationAfterSwap; textureBias=$data.textureBias; textureMinLod=$data.textureMinLod; minifiedMip=$data.minifiedMip; sampledMip=$data.sampledMip; activeUnitRestored=[bool]$data.activeUnitRestored; samplerBound=[bool]$data.samplerBound; samplerBias=$data.samplerBias; samplerMinLod=$data.samplerMinLod; gameExecuted=[bool]$data.gameExecuted; physicalGpuTested=[bool]$data.physicalGpuTested })
            $passed = $exit -eq 0 -and $data.importLoaded -eq $true -and $data.anchorCalled -eq $false `
                -and $data.softwareRenderer -eq $true -and $data.depthTestEnabled -eq $false `
                -and $data.parametersPersistAfterDraw -eq $true -and $data.pixelsChanged -eq $true `
                -and $data.drawMutationAfterSwap -eq $true -and $data.textureBias -eq 3.0 `
                -and $data.textureMinLod -eq 3.0 -and $data.minifiedMip -eq 6 `
                -and $data.sampledMip -gt 0 -and $data.activeUnitRestored -eq $true `
                -and $data.gameExecuted -eq $false -and $data.physicalGpuTested -eq $false
            if ($bound) { $passed = $passed -and $data.samplerBound -eq $true -and $data.samplerBias -eq 3.0 -and $data.samplerMinLod -eq 3.0 }
            $row = [ordered]@{ name=$case.Name; archiveSha256=$zipHash; dllSha256=$dllHash; sampledMip=[int]$data.sampledMip; minifiedMip=[int]$data.minifiedMip; pixelsChanged=[bool]$data.pixelsChanged; mechanismObserved=[bool]$data.mechanismObserved; outboundBlocked=$true; passed=$passed; gameExecuted=$false; physicalGpuTested=$false }
        } else {
            Require ($data.kind -eq 'production-GraphicsDegrader-WGL-software-probe') 'Unexpected production companion probe schema'
            Write-BoundedEvidence 'Potato paired observed production probe' ([ordered]@{ case=$case.Name; exit=$exit; kind=$data.kind; companionLoaded=[bool]$data.companionLoaded; softwareRenderer=[bool]$data.softwareRenderer; strength=$data.strength; beginChangedCount=$data.beginChangedCount; degradedMip=$data.degradedMip; degradedMinifiedMip=$data.degradedMinifiedMip; offExact=[bool]$data.offExact; stateRestored=[bool]$data.stateRestored; passed=[bool]$data.passed; gameExecuted=[bool]$data.gameExecuted; physicalGpuTested=[bool]$data.physicalGpuTested })
            $passed = $exit -eq 0 -and $data.companionLoaded -eq $true -and $data.softwareRenderer -eq $true `
                -and $data.strength -eq 100 -and $data.beginChangedCount -gt 0 `
                -and $data.degradedMip -eq 3 -and $data.degradedMinifiedMip -eq 6 `
                -and $data.offExact -eq $true -and $data.stateRestored -eq $true `
                -and $data.passed -eq $true -and $data.gameExecuted -eq $false -and $data.physicalGpuTested -eq $false
            $row = [ordered]@{ name=$case.Name; archiveSha256=$zipHash; degradedMip=[int]$data.degradedMip; minifiedMip=[int]$data.degradedMinifiedMip; offExact=[bool]$data.offExact; stateRestored=[bool]$data.stateRestored; outboundBlocked=$true; passed=$passed; gameExecuted=$false; physicalGpuTested=$false }
        }
        $rows += $row
        Write-BoundedEvidence 'Potato ZIP paired WGL evidence' $row
        Require $passed ("Paired software-WGL comparison failed: " + $case.Name)
    }
    $summary = [ordered]@{ scope='Exact potato.zip original DLL and production GraphicsDegrader DLL on the same isolated test-owned mip textures with pinned Mesa llvmpipe; no game/player/physical GPU'; zipSha256=$zipHash; originalDllSha256=$dllHash; caseCount=$rows.Count; everyCasePassed=(@($rows | Where-Object { -not $_.passed }).Count -eq 0); installed=$false; redistributed=$false; gameExecuted=$false; physicalGpuTested=$false }
    Write-BoundedEvidence 'Potato ZIP exact paired result' $summary
} finally {
    $cleanupErrors = @()
    foreach ($name in $rules) {
        try {
            Remove-NetFirewallRule -Name $name -ErrorAction Stop
            if (Get-NetFirewallRule -Name $name -ErrorAction SilentlyContinue) { $cleanupErrors += 'firewall rule remains' }
        } catch { $cleanupErrors += ('firewall rule removal: ' + $_.Exception.GetType().Name) }
    }
    foreach ($profile in $profiles) {
        try {
            Set-NetFirewallProfile -Profile ([string]$profile.Name) -Enabled ([string]$profile.Enabled) -ErrorAction Stop | Out-Null
        } catch {
            $reason = [string]$_.Exception.Message
            if ($reason.Length -gt 240) { $reason = $reason.Substring(0,240) }
            $reason = $reason.Replace('%','%25').Replace(':','%3A').Replace("`r",'%0D').Replace("`n",'%0A')
            $cleanupErrors += ('firewall profile restore (' + [string]$profile.Name + '): ' + $_.Exception.GetType().Name + ' ' + $reason)
        }
    }
    try { Remove-Item -LiteralPath $originalPath -Force -ErrorAction Stop }
    catch { $cleanupErrors += ('original DLL cleanup: ' + $_.Exception.GetType().Name) }
    try { Remove-Item -LiteralPath $companionPath -Force -ErrorAction Stop }
    catch { $cleanupErrors += ('companion DLL cleanup: ' + $_.Exception.GetType().Name) }
    if ($cleanupErrors.Count -gt 0) {
        $detail = $cleanupErrors -join '; '
        Write-Output ('::error title=Potato paired cleanup failed::' + $detail)
        throw ('Paired probe cleanup failed: ' + $detail)
    }
    Write-Output '::notice title=Potato paired cleanup::temporary rules removed, firewall profiles restored, and staged DLLs deleted'
}
if (@($rows | Where-Object { -not $_.passed }).Count -ne 0) { throw 'Exact ZIP paired comparison had failing cases' }
'PASS: the exact root potato.zip DLL and the actual production GraphicsDegrader.dll passed the same software-WGL authored mip/pixel fixtures, with the original never installed and all state checked for restoration.' | Out-File $env:GITHUB_STEP_SUMMARY -Append

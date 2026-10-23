[CmdletBinding(SupportsShouldProcess = $true)]
param([switch]$Apply)

$ErrorActionPreference = 'Stop'
$cleanupRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot)).TrimEnd('\')
if (!(Test-Path -LiteralPath (Join-Path $cleanupRoot 'AGENTS.md')) -or
    !(Test-Path -LiteralPath (Join-Path $cleanupRoot 'ProjectSettings/ProjectVersion.txt'))) {
    throw 'Run this tool from its original Unity repository.'
}

# Audited obsolete stock template and metadata for empty retired-UI folders.
$sourceFiles = @(
    'Assets/Settings/Lit2DSceneTemplate.scenetemplate',
    'Assets/Settings/Lit2DSceneTemplate.scenetemplate.meta',
    'Assets/Settings/Scenes/URP2DSceneTemplate.unity',
    'Assets/Settings/Scenes/URP2DSceneTemplate.unity.meta'
)
$emptyFolders = @(
    'Assets/_Aevareth_Monster_Realm/Art/UI/Fantasy',
    'Assets/_Aevareth_Monster_Realm/Art/UI/Skills',
    'Assets/Settings/Scenes'
)
$folderMetadata = @(
    'Assets/_Aevareth_Monster_Realm/Art/UI/Fantasy.meta',
    'Assets/_Aevareth_Monster_Realm/Art/UI/Skills.meta',
    'Assets/Settings/Scenes.meta'
)
$sourceHashes = @{
    'Assets/Settings/Lit2DSceneTemplate.scenetemplate' = 'ca928761bf976c878d54df524a3742c5f1bca53a013b4061abd2c752c8a212aa'
    'Assets/Settings/Lit2DSceneTemplate.scenetemplate.meta' = 'd4cc0f73332c3228945aa64f9c5019f1c1950d77703728c5e9674a0367c5e4d1'
    'Assets/Settings/Scenes/URP2DSceneTemplate.unity' = 'f6fb3e91aaa90417e2920b7f903066833b3b9aea72ddcb5e46b91afa729c2e90'
    'Assets/Settings/Scenes/URP2DSceneTemplate.unity.meta' = 'e7391ff924b7defdf30e0b0b235f8113618481c93f567e0c699c8895a9534579'
    'Assets/Settings/Scenes.meta' = '705b24f629af6836450c9fd2085f781fe11d8633bcaa0c7b3197058b93a766e5'
    'Assets/_Aevareth_Monster_Realm/Art/UI/Fantasy.meta' = '0b2c5e2f220d095d6e67c4d96f4bc7e8a549a4f0b0d0b4c48a23a4e8655b945f'
    'Assets/_Aevareth_Monster_Realm/Art/UI/Skills.meta' = 'b7aed61c8bf8a3e340bffb13c5e4feec76b5e6162d8f121233f626e28c70f62b'
}
$obsoleteBuilds = @(
    'Builds/Windows/2026-10-22-atlas-portrait-v1',
    'Builds/Windows/2026-10-22-farm-recovery-v1',
    'Builds/Windows/2026-10-22-preview-v2',
    'Builds/Windows/2026-10-23-guided-exploration-v1',
    'Builds/Windows/2026-10-23-post-battle-progression-v1',
    'Builds/Windows/2026-10-23-sanctuary-codex-v1'
)
$obsoleteArchives = @(
    'Builds/Windows/Aevareth-Guided-Exploration-2026-10-23.zip',
    'Builds/Windows/Aevareth-Monster-Progression-2026-10-23.zip',
    'Builds/Windows/Aevareth-Portrait-World-Atlas-2026-10-22.zip',
    'Builds/Windows/Aevareth-Sanctuary-Codex-2026-10-23.zip',
    'Builds/Windows/Aevareth-Windows-Farm-Recovery-2026-10-22.zip',
    'Builds/Windows/Aevareth-Windows-Preview-2026-10-22.zip'
)
$duplicateApk = 'Builds/Android/Aevareth-1.0.0-arm64 - Copy.apk'
$generatedCache = 'tools/tests/__pycache__'
$recursiveTargets = $obsoleteBuilds + @($generatedCache)
$retained = @(
    'Builds/Windows/2026-10-23-skill-vfx-v1/Aevareth.exe',
    'Builds/Windows/Aevareth-Skill-VFX-2026-10-23.zip',
    'Builds/Android/Aevareth-1.0.0-arm64.apk'
)

function Get-CheckedCleanupPath([string]$Relative) {
    $absolute = [IO.Path]::GetFullPath((Join-Path $cleanupRoot $Relative))
    if ($Relative.Contains('..') -or
        !$absolute.StartsWith($cleanupRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
        throw "Cleanup path leaves the repository: $Relative"
    }
    # Check every existing ancestor as well as descendants: no junction/symlink
    # may redirect a verified workspace path to a different physical location.
    $candidate = $absolute
    while ($candidate -and $candidate.Length -ge $cleanupRoot.Length) {
        if (Test-Path -LiteralPath $candidate) {
            $item = Get-Item -LiteralPath $candidate -Force
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Reparse point refused: $candidate"
            }
        }
        if ($candidate -eq $cleanupRoot) { break }
        $candidate = Split-Path -Parent $candidate
    }
    return $absolute
}

foreach ($relative in $retained) {
    if (!(Test-Path -LiteralPath (Get-CheckedCleanupPath $relative) -PathType Leaf)) {
        throw "Required retained release is missing: $relative"
    }
}
$running = Get-CimInstance Win32_Process | Where-Object {
    $_.ExecutablePath -and $_.ExecutablePath.StartsWith(
        (Join-Path $cleanupRoot 'Builds') + '\', [StringComparison]::OrdinalIgnoreCase)
}
if ($running) { throw 'Close running preview builds before cleanup.' }

$records = @()
$allTargets = $sourceFiles + $recursiveTargets + $obsoleteArchives + @($duplicateApk) + $folderMetadata
foreach ($relative in $allTargets) {
    $absolute = Get-CheckedCleanupPath $relative
    if (!(Test-Path -LiteralPath $absolute)) { continue }
    $isDirectory = Test-Path -LiteralPath $absolute -PathType Container
    if ($isDirectory -and !($recursiveTargets -contains $relative)) {
        throw "Expected a file, found a folder: $relative"
    }
    if (!$isDirectory -and ($recursiveTargets -contains $relative)) {
        throw "Expected a folder, found a file: $relative"
    }
    $children = if ($isDirectory) { @(Get-ChildItem -LiteralPath $absolute -Recurse -Force) } else { @(Get-Item -LiteralPath $absolute) }
    if ($children | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) {
        throw "Nested reparse point refused: $relative"
    }
    if ($relative -eq $generatedCache -and
        ($children | Where-Object { $_.PSIsContainer -or $_.Extension -ne '.pyc' })) {
        throw 'The generated test cache contains unexpected content.'
    }
    if ($sourceHashes.ContainsKey($relative) -and
        (Get-FileHash -LiteralPath $absolute -Algorithm SHA256).Hash -ne $sourceHashes[$relative]) {
        throw "Source input changed since the audit; refusing cleanup: $relative"
    }
    $files = @($children | Where-Object { !$_.PSIsContainer })
    $records += [pscustomobject][ordered]@{
        path = $relative
        files = $files.Count
        bytes = [long](($files | Measure-Object Length -Sum).Sum)
    }
}

foreach ($relative in $emptyFolders) {
    $absolute = Get-CheckedCleanupPath $relative
    if (!(Test-Path -LiteralPath $absolute)) { continue }
    # Only explicitly selected source files may remain in the template folder.
    foreach ($item in @(Get-ChildItem -LiteralPath $absolute -Force)) {
        $childRelative = $item.FullName.Substring($cleanupRoot.Length + 1).Replace('\', '/')
        if ($item.PSIsContainer -or !($sourceFiles -contains $childRelative)) {
            throw "Folder contains additional content; refusing cleanup: $relative"
        }
    }
}
if (Test-Path -LiteralPath (Get-CheckedCleanupPath $duplicateApk)) {
    $originalHash = (Get-FileHash -LiteralPath (Get-CheckedCleanupPath $retained[2]) -Algorithm SHA256).Hash
    $copyHash = (Get-FileHash -LiteralPath (Get-CheckedCleanupPath $duplicateApk) -Algorithm SHA256).Hash
    if ($originalHash -ne $copyHash) { throw 'The Android copy differs from the canonical APK.' }
}

$fileCount = ($records | Measure-Object files -Sum).Sum
$byteCount = [long](($records | Measure-Object bytes -Sum).Sum)
Write-Output ("Verified plan: {0} files, {1:N2} GiB. Protected production content and current releases retained." -f $fileCount, ($byteCount / 1GB))
if (!$Apply) {
    $records | Format-Table path, files, bytes -AutoSize
    Write-Output 'Read-only. Run with -Apply to remove these exact paths; -Apply -WhatIf previews each removal.'
    return
}

$evidence = Get-CheckedCleanupPath 'Logs/ProjectCleanup/2026-10-23'
$receipt = [ordered]@{ status = 'applying'; records = $records; files = $fileCount; bytes = $byteCount; completedPaths = @(); skippedPaths = @() }
if (!$WhatIfPreference) {
    New-Item -ItemType Directory -Path $evidence -Force -Confirm:$false | Out-Null
    $receiptRelative = 'Logs/ProjectCleanup/2026-10-23/apply-' + [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fffffff') + '.json'
    $receiptPath = Get-CheckedCleanupPath $receiptRelative
    $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
}
# Files first, then the known obsolete builds; folders/metadata are removed only
# when empty. No production artwork, gameplay source, data, prefab or docs target.
$orderedTargets = $sourceFiles + $recursiveTargets + $obsoleteArchives + @($duplicateApk) + $emptyFolders + $folderMetadata
foreach ($relative in $orderedTargets) {
    $absolute = Get-CheckedCleanupPath $relative
    if (!(Test-Path -LiteralPath $absolute)) { continue }
    if ($emptyFolders -contains $relative) {
        if (@(Get-ChildItem -LiteralPath $absolute -Force).Count -ne 0 -and !$WhatIfPreference) {
            $receipt.skippedPaths += $relative
            $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
            continue
        }
    }
    # A declined asset/folder deletion must never remove its surviving metadata.
    if (!$WhatIfPreference -and $relative.EndsWith('.meta') -and
        (Test-Path -LiteralPath $absolute.Substring(0, $absolute.Length - 5))) {
        $receipt.skippedPaths += $relative
        $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
        continue
    }
    if ($PSCmdlet.ShouldProcess($absolute, 'Remove audited obsolete content')) {
        if ($sourceHashes.ContainsKey($relative) -and
            (Get-FileHash -LiteralPath $absolute -Algorithm SHA256).Hash -ne $sourceHashes[$relative]) {
            throw "Source changed after preflight: $relative"
        }
        if ($recursiveTargets -contains $relative) {
            Remove-Item -LiteralPath $absolute -Recurse -Force -Confirm:$false
        } else {
            Remove-Item -LiteralPath $absolute -Force -Confirm:$false
        }
        if (Test-Path -LiteralPath $absolute) { throw "Removal did not complete: $relative" }
        $receipt.completedPaths += $relative
        $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
    } elseif (!$WhatIfPreference) {
        $receipt.skippedPaths += $relative
        $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
    }
}
if (!$WhatIfPreference) {
    $receipt.status = if ($receipt.skippedPaths.Count) { 'partial' } else { 'completed' }
    $receipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptPath -Encoding utf8 -Confirm:$false
    Write-Output ('Cleanup ' + $receipt.status + '. Receipt: ' + $receiptPath)
}

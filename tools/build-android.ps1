param(
    [Parameter(Mandatory=$true)][string]$ValidationProject,
    [Parameter(Mandatory=$true)][string]$OutputApk,
    [Parameter(Mandatory=$true)][string]$EvidenceDirectory,
    [string]$UnityExecutable = 'C:/Program Files/Unity/Hub/Editor/6000.5.6f1/Editor/Unity.exe',
    [string]$Version = '1.0.0',
    [int]$VersionCode = 1
)
$ErrorActionPreference = 'Stop'
$ValidationProject = [IO.Path]::GetFullPath($ValidationProject)
$OutputApk = [IO.Path]::GetFullPath($OutputApk)
$EvidenceDirectory = [IO.Path]::GetFullPath($EvidenceDirectory)
$sourceProject = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
if ($ValidationProject.TrimEnd('\') -eq $sourceProject.TrimEnd('\')) { throw 'Build in an isolated project copy.' }
$settingsPath = Join-Path $ValidationProject 'ProjectSettings/ProjectSettings.asset'
$settings = [IO.File]::ReadAllBytes($settingsPath)
$settingsText = [Text.Encoding]::UTF8.GetString($settings)
if ($settingsText -notmatch 'companyName: CodexValidation' -or $settingsText -notmatch 'productName: AevarethExplorationValidated') { throw 'Wrong validation identity.' }
foreach ($candidate in Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'") {
    if ($candidate.CommandLine -and $candidate.CommandLine.Replace('/','\').Contains($ValidationProject.Replace('/','\'))) { throw 'Validation project is already open.' }
}
if (Test-Path -LiteralPath $OutputApk) { throw 'APK already exists; choose a new output path.' }
$receiptPath = Join-Path $EvidenceDirectory 'run.json'
if (Test-Path -LiteralPath $receiptPath) { throw 'Evidence directory already has a run; choose a new directory.' }

# This is an established release identity. Missing files must be recovered,
# never generated or replaced by the build runner. Keep its directory/ACL intact.
$signingDirectory = Join-Path $env:LOCALAPPDATA 'Aevareth/Signing'
$keystore = Join-Path $signingDirectory 'aevareth-release.jks'
$secretFile = Join-Path $signingDirectory 'aevareth-release.password.dpapi'
if (!(Test-Path -LiteralPath $keystore -PathType Leaf)) { throw 'Retained signing keystore is missing; recover the original before building.' }
if (!(Test-Path -LiteralPath $secretFile -PathType Leaf)) { throw 'Retained signing password file is missing; recover it before building.' }
$expectedCertificateSha256 = '7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3'
$keytool = Join-Path (Split-Path -Parent $UnityExecutable) 'Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe'
if (!(Test-Path -LiteralPath $keytool -PathType Leaf)) { throw 'Unity Android keytool is missing; install the matching Android Build Support.' }
$securePassword = $null
$password = $null
$environmentValues = @{}
$previous = @{}
$unityProcess = $null
$restoreSettings = $false
try {
    try {
        $securePassword = (Get-Content -LiteralPath $secretFile -Raw).Trim() | ConvertTo-SecureString
        $password = [Net.NetworkCredential]::new('', $securePassword).Password
        if ([string]::IsNullOrWhiteSpace($password)) { throw 'Empty password.' }
    }
    catch { throw 'Retained signing password cannot be decrypted for this Windows user; recover it before building.' }

    # Verify continuity before creating evidence, changing the build environment,
    # or starting Unity. Only the keytool child receives the password; its argv
    # and captured output are never logged. Pin English output for stable parsing.
    $keytoolStartInfo = [Diagnostics.ProcessStartInfo]::new()
    $keytoolStartInfo.FileName = $keytool
    $keytoolStartInfo.Arguments = '-J-Duser.language=en -J-Duser.country=US -list -v -keystore "' + $keystore + '" -alias aevareth-release -storepass:env AEVARETH_ANDROID_KEY_PASSWORD'
    $keytoolStartInfo.UseShellExecute = $false
    $keytoolStartInfo.CreateNoWindow = $true
    $keytoolStartInfo.RedirectStandardOutput = $true
    $keytoolStartInfo.RedirectStandardError = $true
    $keytoolStartInfo.EnvironmentVariables['AEVARETH_ANDROID_KEY_PASSWORD'] = $password
    $keytoolProcess = $null
    $keytoolStarted = $false
    $certificateDetails = $null
    try {
        $keytoolProcess = New-Object System.Diagnostics.Process
        $keytoolProcess.StartInfo = $keytoolStartInfo
        if (!$keytoolProcess.Start()) { throw 'Signing continuity verification could not start.' }
        $keytoolStarted = $true
        $standardOutput = $keytoolProcess.StandardOutput.ReadToEndAsync()
        $standardError = $keytoolProcess.StandardError.ReadToEndAsync()
        if (!$keytoolProcess.WaitForExit(30000)) { throw 'Signing continuity verification timed out.' }
        $certificateDetails = $standardOutput.GetAwaiter().GetResult()
        $null = $standardError.GetAwaiter().GetResult()
        if ($keytoolProcess.ExitCode -ne 0) { throw 'Retained signing key/password or required alias could not be verified; recover the original identity before building.' }
        $fingerprint = [regex]::Match($certificateDetails, '(?m)^\s*SHA256:\s*([0-9A-Fa-f:]+)\s*$')
        if ($certificateDetails -notmatch '(?m)^\s*Alias name:\s*aevareth-release\s*$' -or
            $certificateDetails -notmatch '(?m)^\s*Entry type:\s*PrivateKeyEntry\s*$' -or
            !$fingerprint.Success -or
            $fingerprint.Groups[1].Value.Replace(':', '').ToLowerInvariant() -cne $expectedCertificateSha256) {
            throw 'Retained signing certificate does not match the established release identity; restore the original keystore before building.'
        }
    }
    finally {
        try {
            if ($keytoolStarted -and !$keytoolProcess.HasExited) { $keytoolProcess.Kill(); $keytoolProcess.WaitForExit() }
        }
        finally {
            $keytoolStartInfo.EnvironmentVariables.Remove('AEVARETH_ANDROID_KEY_PASSWORD')
            if ($keytoolProcess) { $keytoolProcess.Dispose() }
            $certificateDetails = $null
            $standardOutput = $null
            $standardError = $null
        }
    }

    New-Item -ItemType Directory -Path $EvidenceDirectory -Force | Out-Null
    $environmentValues = @{
        AEVARETH_ANDROID_KEY_PASSWORD = $password
        AEVARETH_ANDROID_KEYSTORE = $keystore
        AEVARETH_ANDROID_KEY_ALIAS = 'aevareth-release'
        AEVARETH_ANDROID_OUTPUT = $OutputApk
        AEVARETH_ANDROID_RECEIPT = (Join-Path $EvidenceDirectory 'build.json')
        AEVARETH_ANDROID_VERSION = $Version
        AEVARETH_ANDROID_VERSION_CODE = [string]$VersionCode
    }
    foreach ($name in $environmentValues.Keys) {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $environmentValues[$name], 'Process')
    }
    $unityArguments = @('-batchmode','--burst-disable-compilation','-quit','-buildTarget','Android','-projectPath',$ValidationProject,'-executeMethod','Aevareth.Editor.AndroidReleaseBuild.Build','-logFile',(Join-Path $EvidenceDirectory 'editor.log'))
    $record = [ordered]@{ startedUtc=[DateTime]::UtcNow.ToString('o'); project=$ValidationProject; apk=$OutputApk; version=$Version; versionCode=$VersionCode; signingCertificateSha256=$expectedCertificateSha256; arguments=$unityArguments; processId=$null; exitCode=$null }
    $restoreSettings = $true
    $unityProcess = Start-Process -FilePath $UnityExecutable -ArgumentList ($unityArguments | ForEach-Object { '"' + $_ + '"' }) -WindowStyle Hidden -PassThru
    $record.processId = $unityProcess.Id
    $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    Write-Output ('Android build started, PID ' + $unityProcess.Id)
    $deadline = [DateTime]::UtcNow.AddMinutes(60)
    while (-not $unityProcess.WaitForExit(10000)) {
        if ([DateTime]::UtcNow -gt $deadline) { Stop-Process -Id $unityProcess.Id; $unityProcess.WaitForExit(); throw 'Build exceeded sixty minutes.' }
    }
    $record.exitCode = $unityProcess.ExitCode
    $record.completedUtc = [DateTime]::UtcNow.ToString('o')
    $record | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    if ($unityProcess.ExitCode -ne 0 -or !(Test-Path -LiteralPath $OutputApk)) { throw 'Android build failed; see evidence directory.' }
    Write-Output ('Android build completed: ' + $OutputApk)
}
finally {
    try {
        if ($unityProcess -and -not $unityProcess.HasExited) {
            Stop-Process -Id $unityProcess.Id
            $unityProcess.WaitForExit()
        }
    }
    finally {
        try { if ($restoreSettings) { [IO.File]::WriteAllBytes($settingsPath, $settings) } }
        finally {
            foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
            $password = $null
            if ($securePassword) { $securePassword.Dispose() }
            $environmentValues.Clear()
        }
    }
}

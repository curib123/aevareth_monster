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
New-Item -ItemType Directory -Path $EvidenceDirectory -Force | Out-Null
$receiptPath = Join-Path $EvidenceDirectory 'run.json'
if (Test-Path -LiteralPath $receiptPath) { throw 'Evidence directory already has a run; choose a new directory.' }

# Retain the signing identity outside the repository. DPAPI binds the encrypted
# password to the current Windows user; no password is written to logs or argv.
$signingDirectory = Join-Path $env:LOCALAPPDATA 'Aevareth/Signing'
$keystore = Join-Path $signingDirectory 'aevareth-release.jks'
$secretFile = Join-Path $signingDirectory 'aevareth-release.password.dpapi'
New-Item -ItemType Directory -Path $signingDirectory -Force | Out-Null
$accountSid = [Security.Principal.WindowsIdentity]::GetCurrent().User
$acl = New-Object Security.AccessControl.DirectorySecurity
$acl.SetAccessRuleProtection($true, $false)
$acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($accountSid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow'))
[IO.Directory]::SetAccessControl($signingDirectory, $acl)
if ((Test-Path -LiteralPath $keystore) -and !(Test-Path -LiteralPath $secretFile)) { throw 'Signing key exists without its password file; recover it before building.' }
if (!(Test-Path -LiteralPath $secretFile)) {
    $randomBytes = New-Object byte[] 48
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($randomBytes)
    $rng.Dispose()
    $secret = ConvertTo-SecureString ([Convert]::ToBase64String($randomBytes)) -AsPlainText -Force
    $secret | ConvertFrom-SecureString | Set-Content -LiteralPath $secretFile -Encoding ascii
}
$securePassword = (Get-Content -LiteralPath $secretFile -Raw).Trim() | ConvertTo-SecureString
$password = [Net.NetworkCredential]::new('', $securePassword).Password
$environmentValues = @{
    AEVARETH_ANDROID_KEY_PASSWORD = $password
    AEVARETH_ANDROID_KEYSTORE = $keystore
    AEVARETH_ANDROID_KEY_ALIAS = 'aevareth-release'
    AEVARETH_ANDROID_OUTPUT = $OutputApk
    AEVARETH_ANDROID_RECEIPT = (Join-Path $EvidenceDirectory 'build.json')
    AEVARETH_ANDROID_VERSION = $Version
    AEVARETH_ANDROID_VERSION_CODE = [string]$VersionCode
}
$previous = @{}
foreach ($name in $environmentValues.Keys) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    [Environment]::SetEnvironmentVariable($name, $environmentValues[$name], 'Process')
}
try {
    if (!(Test-Path -LiteralPath $keystore)) {
        $keytool = Join-Path (Split-Path -Parent $UnityExecutable) 'Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe'
        & $keytool -genkeypair -keystore $keystore -storetype JKS -alias 'aevareth-release' -keyalg RSA -keysize 4096 -validity 10000 -dname 'CN=Aevareth Monster Realm, OU=Game Development, O=Curib' -storepass:env AEVARETH_ANDROID_KEY_PASSWORD -keypass:env AEVARETH_ANDROID_KEY_PASSWORD -noprompt
        if ($LASTEXITCODE -ne 0) { throw 'Signing key generation failed.' }
    }
    $unityArguments = @('-batchmode','--burst-disable-compilation','-quit','-buildTarget','Android','-projectPath',$ValidationProject,'-executeMethod','Aevareth.Editor.AndroidReleaseBuild.Build','-logFile',(Join-Path $EvidenceDirectory 'editor.log'))
    $record = [ordered]@{ startedUtc=[DateTime]::UtcNow.ToString('o'); project=$ValidationProject; apk=$OutputApk; version=$Version; versionCode=$VersionCode; arguments=$unityArguments; processId=$null; exitCode=$null }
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
    if ($unityProcess -and -not $unityProcess.HasExited) {
        Stop-Process -Id $unityProcess.Id
        $unityProcess.WaitForExit()
    }
    [IO.File]::WriteAllBytes($settingsPath, $settings)
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    $password = $null
    $environmentValues.Clear()
}

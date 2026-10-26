"""Run the Android runner against disposable signing/toolchain fixtures only."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


REPOSITORY = Path(__file__).resolve().parents[2]
RUNNER = REPOSITORY / "tools/build-android.ps1"
POWERSHELL = shutil.which("powershell.exe")
CERTIFICATE = "7F:E2:B9:CF:65:60:80:7C:AE:20:24:D2:11:8C:22:A3:45:AC:22:EF:1E:2D:0C:62:E6:10:52:CA:27:84:AE:B3"


@unittest.skipUnless(os.name == "nt" and POWERSHELL, "Windows PowerShell and DPAPI are required")
class AndroidSigningTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="aevareth-signing-test-")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.project = self.root / "candidate"
        self.settings = self.project / "ProjectSettings/ProjectSettings.asset"
        self.settings.parent.mkdir(parents=True)
        self.original_settings = b"companyName: CodexValidation\r\nproductName: AevarethExplorationValidated\r\nfixture: unchanged\r\n"
        self.settings.write_bytes(self.original_settings)
        self.local_data = self.root / "local-data"
        self.signing = self.local_data / "Aevareth/Signing"
        self.signing.mkdir(parents=True)
        self.keystore = self.signing / "aevareth-release.jks"
        self.keystore.write_bytes(b"disposable fake keystore, never an actual signing key")
        self.secret_file = self.signing / "aevareth-release.password.dpapi"
        self.unity = self.root / "editor/Unity.exe"
        self.unity.parent.mkdir()
        self.unity.write_bytes(b"native process is replaced only in the test harness")
        self.keytool = self.unity.parent / "Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe"
        self.keytool.parent.mkdir(parents=True)
        self.keytool.write_bytes(b"native process is replaced only in the test harness")
        self.apk = self.root / "fixture.apk"
        self.evidence = self.root / "evidence"
        self.trace = self.root / "trace.txt"
        self.harness = self.root / "harness.ps1"
        self.harness.write_text(r'''
param($Runner, $Project, $Apk, $Evidence, $Unity, $SecretFile)
$ErrorActionPreference = 'Stop'
if ($env:FIXTURE_SECRET_MODE -ne 'absent') {
    if ($env:FIXTURE_SECRET_MODE -eq 'invalid') { 'invalid encrypted fixture' | Set-Content -LiteralPath $SecretFile }
    else { ConvertTo-SecureString 'disposable-fixture-password' -AsPlainText -Force | ConvertFrom-SecureString | Set-Content -LiteralPath $SecretFile }
}
$names = @('AEVARETH_ANDROID_KEY_PASSWORD', 'AEVARETH_ANDROID_KEYSTORE', 'AEVARETH_ANDROID_KEY_ALIAS', 'AEVARETH_ANDROID_OUTPUT', 'AEVARETH_ANDROID_RECEIPT', 'AEVARETH_ANDROID_VERSION', 'AEVARETH_ANDROID_VERSION_CODE')
foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, 'fixture-previous-value', 'Process') }
# No native Unity process is queried or launched by a rejection fixture.
function Get-CimInstance {
    param($ClassName, $Filter)
    if ($env:FIXTURE_MODE -eq 'candidate-open') { [pscustomobject]@{ CommandLine = ('Unity.exe -projectPath "' + $Project + '"') } }
}

# Application Control blocks unsigned fixture executables on this machine.
# Replace only native process boundaries; the runner and DPAPI/file logic are real.
function New-Object {
    param([Parameter(Position=0)][string]$TypeName, [Parameter(Position=1)][object[]]$ArgumentList)
    if ($TypeName -ne 'System.Diagnostics.Process') { return Microsoft.PowerShell.Utility\New-Object @PSBoundParameters }
    $fingerprint = if ($env:FIXTURE_MODE -eq 'wrong-certificate') { '0' * 64 } elseif ($env:FIXTURE_MODE -eq 'malformed-certificate') { 'not-a-fingerprint' } else { $env:FIXTURE_CERTIFICATE }
    $entryType = if ($env:FIXTURE_MODE -eq 'trusted-entry') { 'trustedCertEntry' } else { 'PrivateKeyEntry' }
    $details = "Alias name: aevareth-release`nEntry type: $entryType`nCertificate chain length: 1`nCertificate[1]:`nOwner: CN=Signing fixture`nCertificate fingerprints:`n SHA256: $fingerprint`n"
    $process = [pscustomobject]@{
        StartInfo=$null; StandardOutput=[IO.StringReader]::new($details); StandardError=[IO.StringReader]::new('');
        ExitCode=$(if ($env:FIXTURE_MODE -eq 'wrong-alias') { 1 } else { 0 }); HasExited=($env:FIXTURE_MODE -ne 'keytool-timeout')
    }
    $process | Add-Member ScriptMethod Start {
        [IO.File]::AppendAllText($env:FIXTURE_TRACE, "keytool`n")
        $arguments = $this.StartInfo.Arguments
        if ($arguments -notmatch '-list' -or $arguments -notmatch '-v' -or $arguments -notmatch '-alias aevareth-release' -or
            $arguments -notmatch '-storepass:env AEVARETH_ANDROID_KEY_PASSWORD' -or $arguments -match '-genkeypair' -or
            $arguments -match 'disposable-fixture-password' -or $this.StartInfo.UseShellExecute -or
            -not $this.StartInfo.RedirectStandardOutput -or -not $this.StartInfo.RedirectStandardError -or
            -not $this.StartInfo.CreateNoWindow -or
            $this.StartInfo.EnvironmentVariables['AEVARETH_ANDROID_KEY_PASSWORD'] -cne 'disposable-fixture-password') { throw 'Unsafe keytool process configuration.' }
        if ([Environment]::GetEnvironmentVariable('AEVARETH_ANDROID_OUTPUT', 'Process') -ceq 'fixture-previous-value' -and
            [Environment]::GetEnvironmentVariable('AEVARETH_ANDROID_KEY_PASSWORD', 'Process') -ceq 'fixture-previous-value') {
            [IO.File]::AppendAllText($env:FIXTURE_TRACE, "keytool-environment-clean`n")
        }
        if ($env:FIXTURE_MODE -eq 'keytool-start-fails') { return $false }
        return $true
    }
    $process | Add-Member ScriptMethod WaitForExit { param($Milliseconds) return $this.HasExited }
    $process | Add-Member ScriptMethod Kill { $this.HasExited = $true; [IO.File]::AppendAllText($env:FIXTURE_TRACE, "keytool-killed`n") }
    $process | Add-Member ScriptMethod Dispose { }
    $global:FixtureKeytoolProcess = $process
    return $process
}
function Start-Process {
    param($FilePath, $ArgumentList, $WindowStyle, [switch]$PassThru)
    if ($FilePath -cne $Unity -or $WindowStyle -ne 'Hidden' -or -not $PassThru) { throw 'Unexpected Unity process configuration.' }
    [IO.File]::AppendAllText($env:FIXTURE_TRACE, "unity`n")
    [IO.File]::WriteAllText((Join-Path $Project 'ProjectSettings/ProjectSettings.asset'), 'fixture Unity changed settings')
    if ($env:FIXTURE_MODE -ne 'unity-fails') { [IO.File]::WriteAllText($env:AEVARETH_ANDROID_OUTPUT, 'fixture APK') }
    $process = [pscustomobject]@{ Id=12345; ExitCode=$(if ($env:FIXTURE_MODE -eq 'unity-fails') { 3 } else { 0 }); HasExited=$true }
    $process | Add-Member ScriptMethod WaitForExit { param($Milliseconds) return $true }
    return $process
}
$before = @{}
if (Test-Path -LiteralPath (Split-Path -Parent $SecretFile)) {
    foreach ($file in Get-ChildItem -LiteralPath (Split-Path -Parent $SecretFile) -File) { $before[$file.Name] = [Convert]::ToBase64String([IO.File]::ReadAllBytes($file.FullName)) }
}
$failure = $null
try { & $Runner -ValidationProject $Project -OutputApk $Apk -EvidenceDirectory $Evidence -UnityExecutable $Unity -Version '1.0.3' -VersionCode 4 | Out-Null }
catch { $failure = $_.Exception.Message }
$after = @{}
if (Test-Path -LiteralPath (Split-Path -Parent $SecretFile)) {
    foreach ($file in Get-ChildItem -LiteralPath (Split-Path -Parent $SecretFile) -File) { $after[$file.Name] = [Convert]::ToBase64String([IO.File]::ReadAllBytes($file.FullName)) }
}
$filesUnchanged = ($before.Count -eq $after.Count)
foreach ($name in $before.Keys) { if ($before[$name] -cne $after[$name]) { $filesUnchanged = $false } }
$environmentUnchanged = $true
foreach ($name in $names) { if ([Environment]::GetEnvironmentVariable($name, 'Process') -cne 'fixture-previous-value') { $environmentUnchanged = $false } }
$childPasswordCleared = ($null -eq $global:FixtureKeytoolProcess -or $global:FixtureKeytoolProcess.StartInfo.EnvironmentVariables['AEVARETH_ANDROID_KEY_PASSWORD'] -ne 'disposable-fixture-password')
[ordered]@{ error=$failure; signingFilesUnchanged=$filesUnchanged; environmentUnchanged=$environmentUnchanged; childPasswordCleared=$childPasswordCleared } | ConvertTo-Json -Compress
''', encoding="utf-8")

    def run_fixture(self, *, mode="valid", secret="valid", project=None):
        self.settings_last_write = self.settings.stat().st_mtime_ns
        environment = os.environ.copy()
        environment.update({
            "LOCALAPPDATA": str(self.local_data), "FIXTURE_TRACE": str(self.trace),
            "FIXTURE_MODE": mode, "FIXTURE_SECRET_MODE": secret,
            "FIXTURE_CERTIFICATE": CERTIFICATE,
        })
        result = subprocess.run(
            [POWERSHELL, "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", str(self.harness),
             str(RUNNER), str(project or self.project), str(self.apk), str(self.evidence), str(self.unity), str(self.secret_file)],
            env=environment, capture_output=True, text=True, timeout=60,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertNotIn("disposable-fixture-password", result.stdout + result.stderr)
        self.assertEqual(result.stderr, "")
        return json.loads(result.stdout)

    def assert_rejected_before_build(self, result, *, checked_certificate=False, stopped_keytool=False):
        self.assertIsNotNone(result["error"], result)
        self.assertTrue(result["signingFilesUnchanged"])
        self.assertTrue(result["environmentUnchanged"])
        self.assertTrue(result["childPasswordCleared"])
        self.assertEqual(self.settings.read_bytes(), self.original_settings)
        self.assertEqual(self.settings.stat().st_mtime_ns, self.settings_last_write, "rejection must not rewrite candidate settings")
        self.assertFalse(self.apk.exists())
        self.assertFalse(self.evidence.exists(), "rejection must precede evidence-directory creation")
        events = self.trace.read_text().splitlines() if self.trace.exists() else []
        expected_events = ["keytool", "keytool-environment-clean"] if checked_certificate else []
        if stopped_keytool:
            expected_events.append("keytool-killed")
        self.assertEqual(events, expected_events)

    def test_missing_signing_directory_is_not_created(self):
        shutil.rmtree(self.signing)
        result = self.run_fixture(secret="absent")
        self.assert_rejected_before_build(result)
        self.assertFalse(self.signing.exists())

    def test_missing_keystore_with_retained_password_is_not_replaced(self):
        self.keystore.unlink()
        self.assert_rejected_before_build(self.run_fixture())

    def test_missing_password_is_not_generated(self):
        self.assert_rejected_before_build(self.run_fixture(secret="absent"))

    def test_unreadable_dpapi_password_is_rejected_without_changes(self):
        self.assert_rejected_before_build(self.run_fixture(secret="invalid"))

    def test_missing_keytool_stops_before_build_setup(self):
        self.keytool.unlink()
        self.assert_rejected_before_build(self.run_fixture())

    def test_wrong_alias_stops_before_build_setup(self):
        self.assert_rejected_before_build(self.run_fixture(mode="wrong-alias"), checked_certificate=True)

    def test_wrong_certificate_stops_before_build_setup(self):
        self.assert_rejected_before_build(self.run_fixture(mode="wrong-certificate"), checked_certificate=True)

    def test_certificate_only_alias_cannot_be_used_as_signing_key(self):
        self.assert_rejected_before_build(self.run_fixture(mode="trusted-entry"), checked_certificate=True)

    def test_malformed_certificate_output_stops_before_build_setup(self):
        self.assert_rejected_before_build(self.run_fixture(mode="malformed-certificate"), checked_certificate=True)

    def test_keytool_start_failure_cleans_child_password_without_build_setup(self):
        self.assert_rejected_before_build(self.run_fixture(mode="keytool-start-fails"), checked_certificate=True)

    def test_keytool_timeout_stops_child_and_cleans_password_without_build_setup(self):
        self.assert_rejected_before_build(self.run_fixture(mode="keytool-timeout"), checked_certificate=True, stopped_keytool=True)

    def test_matching_retained_certificate_builds_and_restores_settings_and_environment(self):
        result = self.run_fixture()
        self.assertIsNone(result["error"], result)
        self.assertTrue(result["signingFilesUnchanged"])
        self.assertTrue(result["environmentUnchanged"])
        self.assertTrue(result["childPasswordCleared"])
        self.assertEqual(self.settings.read_bytes(), self.original_settings)
        self.assertEqual(self.trace.read_text().splitlines(), ["keytool", "keytool-environment-clean", "unity"])
        self.assertEqual(self.apk.read_text(), "fixture APK")
        receipt = json.loads((self.evidence / "run.json").read_text(encoding="utf-8-sig"))
        self.assertEqual(receipt["exitCode"], 0)
        self.assertEqual(receipt["versionCode"], 4)
        self.assertEqual(receipt["version"], "1.0.3")
        self.assertEqual(receipt["signingCertificateSha256"], "7fe2b9cf6560807cae2024d2118c22a345ac22ef1e2d0c62e61052ca2784aeb3")

    def test_unity_failure_restores_settings_and_environment(self):
        result = self.run_fixture(mode="unity-fails")
        self.assertIsNotNone(result["error"])
        self.assertTrue(result["signingFilesUnchanged"])
        self.assertTrue(result["environmentUnchanged"])
        self.assertTrue(result["childPasswordCleared"])
        self.assertEqual(self.settings.read_bytes(), self.original_settings)
        self.assertEqual(self.trace.read_text().splitlines(), ["keytool", "keytool-environment-clean", "unity"])
        self.assertFalse(self.apk.exists())

    def test_source_project_is_still_rejected(self):
        self.assert_rejected_before_build(self.run_fixture(project=REPOSITORY))

    def test_wrong_validation_identity_is_still_rejected(self):
        self.original_settings = b"companyName: Player\nproductName: Aevareth Monster Realm\n"
        self.settings.write_bytes(self.original_settings)
        self.assert_rejected_before_build(self.run_fixture())

    def test_open_validation_project_is_still_rejected(self):
        self.assert_rejected_before_build(self.run_fixture(mode="candidate-open"))


if __name__ == "__main__":
    unittest.main()

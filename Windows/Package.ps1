param(
    [Parameter(Mandatory)][string]$WixBin,
    [ValidateSet('legacy', 'x64', 'arm64')][string[]]$Architecture = @('legacy'),
    [string]$SignTool,
    [ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$SigningThumbprint,
    [ValidatePattern('^https://')][string]$TimestampUrl
)
$ErrorActionPreference = 'Stop'
if (($SignTool -or $SigningThumbprint -or $TimestampUrl) -and
    !($SignTool -and $SigningThumbprint -and $TimestampUrl)) {
    throw 'Signing a release requires -SignTool, -SigningThumbprint, and -TimestampUrl together.'
}
function Sign-ReleaseFile([string]$Path) {
    if (!$SigningThumbprint) { return }
    & $SignTool sign /sha1 $SigningThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 $Path
    if ($LASTEXITCODE -ne 0) { throw "Signing failed for $Path." }
    & $SignTool verify /pa /all $Path
    if ($LASTEXITCODE -ne 0) { throw "Authenticode verification failed for $Path." }
}
$root = Split-Path $PSScriptRoot
$wix = (Resolve-Path -LiteralPath $WixBin).Path
& (Join-Path $PSScriptRoot 'Build.ps1')

$exe = Join-Path $root 'dist\BatteryViewer.exe'
$version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version
$release = Join-Path $root 'dist\release'
New-Item -ItemType Directory -Force $release | Out-Null
$stage = Join-Path $env:TEMP ("BatteryViewerPackage-" + [Guid]::NewGuid())
New-Item -ItemType Directory $stage | Out-Null

try {
    $portable = Join-Path $stage 'BatteryViewer.exe'
    $installerSource = Join-Path $stage 'Installer.wxs'
    Copy-Item -LiteralPath $exe -Destination $portable
    # WiX 3 cannot open sources through some VM shares with trailing spaces in folder names.
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Installer.wxs') -Destination $installerSource
    Sign-ReleaseFile $portable
    foreach ($target in ($Architecture | Select-Object -Unique)) {
        $platform = if ($target -eq 'legacy') { 'x86' } else { $target }
        $suffix = if ($target -eq 'legacy') { '' } else { "-$($target.ToLowerInvariant())" }
        $msiName = "Battery-Viewer-$($version.ToString(2))-Windows$suffix-Setup.msi"
        $object = Join-Path $stage "$platform.wixobj"
        $msi = Join-Path $stage $msiName
        $componentId = if ($target -eq 'legacy') { '2A9D0817-1D27-47C8-A24D-DFB05487030D' } else { '5AF8B015-3F3D-4ABF-98B6-FBDB37301CE6' }
        $stagedExe = $portable
        if ($target -ne 'legacy') {
            $stagedExe = Join-Path $stage "$platform\BatteryViewer.exe"
            & (Join-Path $PSScriptRoot 'Build.ps1') -Architecture $platform -OutputPath $stagedExe
            Sign-ReleaseFile $stagedExe
        }
        & (Join-Path $wix 'candle.exe') -nologo -arch $platform "-dProductVersion=$($version.ToString(3))" "-dAppPath=$stagedExe" "-dViewerComponentGuid=$componentId" -out $object $installerSource
        if ($LASTEXITCODE -ne 0) { throw "WiX could not compile the $platform installer source." }
        & (Join-Path $wix 'light.exe') -nologo -spdb -out $msi $object
        if ($LASTEXITCODE -ne 0) { throw "WiX could not link or validate the $platform installer." }
        Sign-ReleaseFile $msi
        Copy-Item -LiteralPath $msi -Destination (Join-Path $release $msiName) -Force
        Write-Output "Packaged $(Join-Path $release $msiName)"
    }
    Copy-Item -LiteralPath $portable -Destination (Join-Path $release "Battery-Viewer-$($version.ToString(2))-Windows-Portable.exe") -Force
} finally {
    Remove-Item -LiteralPath $stage -Recurse -Force
}

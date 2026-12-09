param(
    [switch]$Install,
    [ValidateSet('anycpu', 'x64', 'arm64')][string]$Architecture = 'anycpu',
    [string]$OutputPath
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dist = Join-Path $root 'dist'
$exe = if ($OutputPath) { $OutputPath } else { Join-Path $dist 'BatteryViewer.exe' }
New-Item -ItemType Directory -Force (Split-Path $exe -Parent) | Out-Null
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$armFramework = "$env:WINDIR\Microsoft.NET\FrameworkArm64\v4.0.30319"
$refFolder = if ($Architecture -eq 'arm64' -and (Test-Path "$armFramework\WPF\PresentationCore.dll")) { $armFramework } else { $framework }
$sdkRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata"
$sdk = Get-ChildItem $sdkRoot -Directory | Where-Object { $_.Name -match '^10\.0\.' } | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) { throw 'Install the Windows 10 or 11 SDK to build Battery Viewer.' }
$refs = @('mscorlib.dll','System.dll','System.Core.dll','System.Xml.dll','System.Xaml.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Runtime.dll','System.Runtime.InteropServices.WindowsRuntime.dll','System.Runtime.WindowsRuntime.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll','WPF\UIAutomationTypes.dll') | ForEach-Object { "/reference:$refFolder\$_" }
$refs += "/reference:$($sdk.FullName)\Windows.winmd"
$resources = Get-ChildItem "$PSScriptRoot\*.xaml" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$sources = (Get-ChildItem "$PSScriptRoot\*.cs").FullName
$flags = @('/nologo', '/optimize+', '/target:winexe', "/platform:$Architecture", '/codepage:65001',
    "/out:$exe", "/win32manifest:$PSScriptRoot\app.manifest", "/win32icon:$root\windows App Files\Project files\ApIcon.ico")
if ($Architecture -eq 'arm64') {
    $dotnet = Get-Command dotnet -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$dotnet) { throw 'Install a current .NET SDK to compile the ARM64 executable.' }
    # The .NET Framework C# compiler supports x64 but cannot emit ARM64.
    $compiler = (& $dotnet.Source --list-sdks | ForEach-Object {
        if ($_ -match '^(\S+) \[(.+)\]$') { Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll" }
    } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -Last 1)
    if (!$compiler) { throw 'No C# compiler was found in the installed .NET SDKs.' }
    & $dotnet.Source exec $compiler /noconfig /nostdlib @flags @refs @resources @sources
} else {
    & "$framework\csc.exe" /noconfig /nostdlib @flags @refs @resources @sources
}
if ($LASTEXITCODE -ne 0) { throw "Compilation failed." }
Write-Output "Built $exe"
if ($Install) {
    $folder = Join-Path $env:LOCALAPPDATA 'Programs\Battery Percent Viewer'
    $installed = Join-Path $folder 'BatteryViewer.exe'
    $userSid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    Get-Process BatteryViewer -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $installed } | ForEach-Object {
        $quit = $null
        if ([Threading.EventWaitHandle]::TryOpenExisting("Local\BatteryPercentViewer.$userSid.Quit", [ref]$quit)) {
            try { [void]$quit.Set() } finally { $quit.Dispose() }
        } else {
            [void]$_.CloseMainWindow()
        }
        if (!$_.WaitForExit(5000)) { throw 'Quit Battery Viewer and run the installer again.' }
    }
    New-Item -ItemType Directory -Force $folder | Out-Null
    Copy-Item $exe $installed -Force
    $link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Battery % Viewer.lnk'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    $shortcut.TargetPath = $installed
    $shortcut.WorkingDirectory = $folder
    $shortcut.Save()
    Write-Output "Installed $installed and $link"
}

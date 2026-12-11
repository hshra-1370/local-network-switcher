$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$srcDir = Join-Path $root "src\NetSwitch"
$distDir = Join-Path $root "dist"
$distAssetsDir = Join-Path $distDir "Assets"
$testBinDir = Join-Path $root "tests\bin"

New-Item -ItemType Directory -Force -Path $distDir | Out-Null
New-Item -ItemType Directory -Force -Path $distAssetsDir | Out-Null
New-Item -ItemType Directory -Force -Path $testBinDir | Out-Null

$exePath = Join-Path $distDir "NetSwitch.exe"
$icoSrc = Join-Path $srcDir "Assets\NetSwitch.ico"
$manifestSrc = Join-Path $srcDir "Assets\app.manifest"
$configSrc = Join-Path $srcDir "config.json"

$appSources = @(
    (Join-Path $srcDir "AppConfig.cs"),
    (Join-Path $srcDir "CommandLineOptions.cs"),
    (Join-Path $srcDir "ElevationHelper.cs"),
    (Join-Path $srcDir "IconFactory.cs"),
    (Join-Path $srcDir "IpcHelper.cs"),
    (Join-Path $srcDir "NetworkManager.cs"),
    (Join-Path $srcDir "Program.cs"),
    (Join-Path $srcDir "ShortcutHelper.cs"),
    (Join-Path $srcDir "ToastForm.cs"),
    (Join-Path $srcDir "TrayApplicationContext.cs")
)

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:Microsoft.CSharp.dll"
)

Write-Host "Building NetSwitch.exe..."
& $csc /nologo /optimize+ /platform:anycpu /target:winexe `
    "/out:$exePath" `
    "/win32icon:$icoSrc" `
    "/win32manifest:$manifestSrc" `
    @refs `
    @appSources
if ($LASTEXITCODE -ne 0) {
    throw "csc failed building NetSwitch.exe (exit $LASTEXITCODE)"
}

Copy-Item $icoSrc (Join-Path $distAssetsDir "NetSwitch.ico") -Force
if (-not (Test-Path (Join-Path $distDir "config.json"))) {
    Copy-Item $configSrc (Join-Path $distDir "config.json") -Force
}

# Build unit test runner
$testExePath = Join-Path $testBinDir "NetSwitch.Tests.exe"
$testSources = @(
    (Join-Path $srcDir "AppConfig.cs"),
    (Join-Path $srcDir "CommandLineOptions.cs"),
    (Join-Path $srcDir "ElevationHelper.cs"),
    (Join-Path $srcDir "IconFactory.cs"),
    (Join-Path $srcDir "NetworkManager.cs"),
    (Join-Path $srcDir "ShortcutHelper.cs"),
    (Join-Path $root "tests\NetSwitch.Tests\Program.cs")
)

Write-Host "Building NetSwitch.Tests.exe..."
& $csc /nologo /optimize+ /platform:anycpu /target:exe `
    "/out:$testExePath" `
    @refs `
    @testSources
if ($LASTEXITCODE -ne 0) {
    throw "csc failed building NetSwitch.Tests.exe (exit $LASTEXITCODE)"
}

# Generate ready-to-use .lnk shortcuts inside dist\
$shell = New-Object -ComObject WScript.Shell
try {
    $distIcon = Join-Path $distAssetsDir "NetSwitch.ico"

    $toggleLnk = $shell.CreateShortcut((Join-Path $distDir "NetSwitch Toggle.lnk"))
    $toggleLnk.TargetPath = $exePath
    $toggleLnk.Arguments = "--toggle"
    $toggleLnk.WorkingDirectory = $distDir
    $toggleLnk.Description = "Toggle Wi-Fi and Wired Ethernet (NetSwitch)"
    $toggleLnk.IconLocation = "$distIcon,0"
    $toggleLnk.Save()

    $trayLnk = $shell.CreateShortcut((Join-Path $distDir "NetSwitch Tray.lnk"))
    $trayLnk.TargetPath = $exePath
    $trayLnk.Arguments = ""
    $trayLnk.WorkingDirectory = $distDir
    $trayLnk.Description = "Launch NetSwitch System Tray Monitor"
    $trayLnk.IconLocation = "$distIcon,0"
    $trayLnk.Save()
}
finally {
    [void][System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell)
}

Write-Host "Build completed: $exePath"

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$outDir = Join-Path $root "build"

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir | Out-Null
}

$refs = @(
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\WindowsBase.dll",
    "/r:$fx\System.Xaml.dll",
    "/r:$fx\System.Core.dll",
    "/r:$fx\System.Drawing.dll",
    "/r:$fx\System.Windows.Forms.dll",
    "/r:$fx\System.Web.Extensions.dll",
    "/r:$fx\System.Security.dll",
    "/r:$fx\System.Net.Http.dll"
)

$appSrc = @(
    (Join-Path $root "src\AssemblyInfo.cs"),
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\Storage.cs"),
    (Join-Path $root "src\NativeApi.cs"),
    (Join-Path $root "src\CoreServices.cs"),
    (Join-Path $root "src\ThemeManager.cs"),
    (Join-Path $root "src\MainWindow.cs"),
    (Join-Path $root "src\ModulesA.cs"),
    (Join-Path $root "src\ModulesB.cs"),
    (Join-Path $root "src\Program.cs")
)

$exePath = Join-Path $outDir "NotchDesk.exe"
Write-Host "Building $exePath..."
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$exePath" @refs @appSrc
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

$testSrc = @(
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\Storage.cs"),
    (Join-Path $root "src\NativeApi.cs"),
    (Join-Path $root "src\CoreServices.cs"),
    (Join-Path $root "tests\Tests.cs")
)
$testExe = Join-Path $outDir "NotchDesk.Tests.exe"
Write-Host "Building $testExe..."
& $csc /nologo /target:exe /platform:anycpu /debug+ "/out:$testExe" @refs @testSrc
if ($LASTEXITCODE -ne 0) { throw "Test build failed with exit code $LASTEXITCODE" }

Write-Host "Running unit tests..."
& $testExe
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed with exit code $LASTEXITCODE" }

Write-Host "Running UI smoke test..."
& $exePath --smoke-test
if ($LASTEXITCODE -ne 0) { throw "UI smoke test failed with exit code $LASTEXITCODE" }

$sizeKb = [Math]::Round((Get-Item $exePath).Length / 1KB, 1)
Write-Host "SUCCESS: $exePath ($sizeKb KB)"

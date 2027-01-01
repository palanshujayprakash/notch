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
    "/r:$fx\System.Net.Http.dll",
    "/r:$fx\System.Management.dll"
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

# Stop running NotchDesk so we always overwrite the single build\NotchDesk.exe
Get-Process -Name "NotchDesk" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 250

# Remove any stale extra executables from build\
Get-ChildItem $outDir -Filter "NotchDesk.*.exe" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
Get-ChildItem $outDir -Filter "NotchDesk.Tests.*" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

Write-Host "Building $exePath..."
& $csc /nologo /target:winexe /platform:anycpu /optimize+ "/out:$exePath" @refs @appSrc
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }

$testSrc = @(
    (Join-Path $root "src\AssemblyInfo.cs"),
    (Join-Path $root "src\Models.cs"),
    (Join-Path $root "src\Storage.cs"),
    (Join-Path $root "src\NativeApi.cs"),
    (Join-Path $root "src\CoreServices.cs"),
    (Join-Path $root "tests\Tests.cs")
)
$testExe = Join-Path $env:TEMP "NotchDesk.Tests.exe"
try {
    Write-Host "Running unit tests..."
    & $csc /nologo /target:exe /platform:anycpu /debug+ "/out:$testExe" @refs @testSrc
    if ($LASTEXITCODE -ne 0) { throw "Test build failed with exit code $LASTEXITCODE" }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed with exit code $LASTEXITCODE" }
}
finally {
    Remove-Item $testExe -Force -ErrorAction SilentlyContinue
    Remove-Item ($testExe -replace '\.exe$', '.pdb') -Force -ErrorAction SilentlyContinue
}

Write-Host "Running UI smoke test..."
$p = Start-Process -FilePath $exePath -ArgumentList "--smoke-test" -NoNewWindow -Wait -PassThru
if ($p.ExitCode -ne 0) { throw "UI smoke test failed with exit code $($p.ExitCode)" }

$sizeKb = [Math]::Round((Get-Item $exePath).Length / 1KB, 1)
Write-Host "SUCCESS: $exePath ($sizeKb KB)"

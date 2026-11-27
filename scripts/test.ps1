[CmdletBinding()]
param(
    [switch]$SkipBuild,
    [switch]$Screenshot,
    [string]$ScreenshotPath = ''
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $SkipBuild) { & (Join-Path $PSScriptRoot 'build.ps1') }
$testDirectory = Join-Path $repositoryRoot 'work\test-output'
[System.IO.Directory]::CreateDirectory($testDirectory) | Out-Null
if (-not [string]::IsNullOrWhiteSpace($ScreenshotPath)) { $Screenshot = $true }
if ($Screenshot) {
    if ([string]::IsNullOrWhiteSpace($ScreenshotPath)) { $ScreenshotPath = Join-Path $testDirectory 'ui-screenshot.png' }
    $ScreenshotPath = [System.IO.Path]::GetFullPath($ScreenshotPath)
    [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($ScreenshotPath)) | Out-Null
}
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $frameworkRoot 'csc.exe'))) {
    $frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compilerPath = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) { throw 'Compilador do .NET Framework não encontrado.' }

# The runner is compiled with the exact production sources and resource. Its own
# STA entry point exercises real WPF controls/events without UI Automation.
$runnerExecutablePath = Join-Path $testDirectory 'GrafeqMath.Tests.exe'
$arguments = @('/nologo', '/target:exe', '/platform:anycpu', '/langversion:5', '/optimize+',
    '/warn:4', '/utf8output', '/codepage:65001', '/main:GrafeqMath.Tests.TestRunner', "/out:$runnerExecutablePath",
    "/resource:$(Join-Path $repositoryRoot 'src\MainWindow.xaml'),MainWindow.xaml")
foreach ($assemblyName in @('System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Xaml.dll', 'System.Runtime.Serialization.dll')) {
    $arguments += "/reference:$(Join-Path $frameworkRoot $assemblyName)"
}
foreach ($assemblyName in @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll',
    'ReachFramework.dll', 'System.Printing.dll', 'UIAutomationTypes.dll')) {
    $arguments += "/reference:$(Join-Path (Join-Path $frameworkRoot 'WPF') $assemblyName)"
}
$arguments += @(Get-ChildItem -LiteralPath (Join-Path $repositoryRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | Select-Object -ExpandProperty FullName)
$arguments += @(Get-ChildItem -LiteralPath (Join-Path $repositoryRoot 'tests') -Filter '*.cs' -File |
    Sort-Object Name | Select-Object -ExpandProperty FullName)
& $compilerPath @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilação dos testes falhou com código $LASTEXITCODE." }
[System.IO.File]::WriteAllText($runnerExecutablePath + '.config', '<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" /></startup></configuration>', (New-Object System.Text.UTF8Encoding($false)))
if ($Screenshot) { & $runnerExecutablePath $testDirectory $ScreenshotPath }
else { & $runnerExecutablePath $testDirectory }
if ($LASTEXITCODE -ne 0) { throw "Testes falharam com código $LASTEXITCODE. Consulte o resultado acima." }

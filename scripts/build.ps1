[CmdletBinding()]
param(
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot 'dist'
}
$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
$frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath (Join-Path $frameworkRoot 'csc.exe'))) {
    $frameworkRoot = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
}
$compilerPath = Join-Path $frameworkRoot 'csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) {
    throw 'Compilador do .NET Framework não encontrado. Instale o .NET Framework 4.8 para Windows.'
}
$xamlPath = Join-Path $repositoryRoot 'src\MainWindow.xaml'
if (-not (Test-Path -LiteralPath $xamlPath)) { throw 'src/MainWindow.xaml não encontrado.' }
$sourcePaths = @(Get-ChildItem -LiteralPath (Join-Path $repositoryRoot 'src') -Filter '*.cs' -File |
    Sort-Object Name | Select-Object -ExpandProperty FullName)
if ($sourcePaths.Count -eq 0) { throw 'Nenhum arquivo C# encontrado em src.' }
[System.IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$executablePath = Join-Path $OutputDirectory 'GrafeqMath.exe'
$arguments = @('/nologo', '/target:winexe', '/platform:anycpu', '/langversion:5',
    '/optimize+', '/warn:4', '/utf8output', '/codepage:65001', "/out:$executablePath", "/resource:$xamlPath,MainWindow.xaml")
foreach ($assemblyName in @('System.dll', 'System.Core.dll', 'System.Xml.dll', 'System.Xaml.dll', 'System.Runtime.Serialization.dll')) {
    $arguments += "/reference:$(Join-Path $frameworkRoot $assemblyName)"
}
foreach ($assemblyName in @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll',
    'ReachFramework.dll', 'System.Printing.dll', 'UIAutomationTypes.dll')) {
    $arguments += "/reference:$(Join-Path (Join-Path $frameworkRoot 'WPF') $assemblyName)"
}
$arguments += $sourcePaths
& $compilerPath @arguments
if ($LASTEXITCODE -ne 0) { throw "Compilação falhou com código $LASTEXITCODE." }
$configuration = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <startup useLegacyV2RuntimeActivationPolicy="true">
    <supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" />
  </startup>
</configuration>
'@
[System.IO.File]::WriteAllText($executablePath + '.config', $configuration, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Compilado: $executablePath"

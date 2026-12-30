[CmdletBinding(DefaultParameterSetName = 'App')]
param(
    [string]$Destination = "$PSScriptRoot\bin",
    [Parameter(ParameterSetName = 'Check')][switch]$Check,
    [Parameter(ParameterSetName = 'Smoke')][switch]$Smoke,
    [Parameter(ParameterSetName = 'Adapters')][switch]$Adapters
)

$ErrorActionPreference = 'Stop'
$net = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$sourceRoot = Join-Path $PSScriptRoot 'src\AgentLight'
$testRoot = Join-Path $PSScriptRoot 'tests'
$output = (New-Item -ItemType Directory -Path $Destination -Force).FullName

# Keep the project file as the single manifest for both Visual Studio and csc.
# This build path works on a machine with the framework but no developer pack.
[xml]$project = Get-Content -LiteralPath "$sourceRoot\AgentLight.csproj" -Raw -Encoding UTF8
$ns = New-Object System.Xml.XmlNamespaceManager -ArgumentList $project.NameTable
$ns.AddNamespace('ms', $project.DocumentElement.NamespaceURI)
$sources = @($project.SelectNodes('//ms:ItemGroup/ms:Compile', $ns) | ForEach-Object {
    Join-Path $sourceRoot $_.Include
})
$references = foreach ($entry in $project.SelectNodes('//ms:ItemGroup/ms:Reference', $ns)) {
    $assembly = "$($entry.Include).dll"
    $wpfAssembly = Join-Path $net "WPF\$assembly"
    if (Test-Path -LiteralPath $wpfAssembly) { $assembly = $wpfAssembly }
    "/reference:$assembly"
}

$icon = Join-Path $sourceRoot $project.SelectSingleNode('//ms:ApplicationIcon', $ns).InnerText
$options = @('/nologo', '/codepage:65001', '/platform:x64', '/optimize+')
$rootNamespace = $project.SelectSingleNode('//ms:RootNamespace', $ns).InnerText
foreach ($entry in $project.SelectNodes('//ms:ItemGroup/ms:EmbeddedResource', $ns)) {
    $pattern = Join-Path $sourceRoot $entry.Include
    foreach ($file in Get-ChildItem -Path $pattern -File) {
        $resource = $file.FullName.Substring($sourceRoot.Length + 1).Replace('\', '.')
        $options += "/resource:$($file.FullName),$rootNamespace.$resource"
    }
}
if ($Adapters) {
    $options += '/define:FIXTURES', '/target:exe', '/main:TaskLight.AdapterChecks', "/out:$output\AdapterChecks.exe"
    $sources += Join-Path $testRoot 'Adapters.cs'
} elseif ($Smoke) {
    $options += "/reference:$net\WPF\UIAutomationProvider.dll"
    $options += '/target:exe', '/main:TaskLight.Host', "/win32icon:$icon", "/out:$output\Smoke.exe"
    $sources += Join-Path $testRoot 'Smoke.cs'
} elseif ($Check) {
    $options += '/define:CHECKS', '/target:exe', '/main:TaskLight.Checks', "/out:$output\Check.exe"
} else {
    $options += '/target:winexe', "/win32icon:$icon", "/out:$output\TaskLight.exe"
}

& "$net\csc.exe" @options @references @sources
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }

foreach ($item in $project.SelectNodes('//ms:ItemGroup/ms:Content', $ns)) {
    if ($item.CopyToOutputDirectory -eq 'PreserveNewest') {
        Copy-Item -LiteralPath (Join-Path $sourceRoot $item.Include) -Destination $output -Force
    }
}

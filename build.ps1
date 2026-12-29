param([string]$Destination = "$PSScriptRoot\bin", [switch]$Check, [switch]$Smoke, [switch]$Adapters)
$ErrorActionPreference='Stop'
$net=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$refs=@('WindowsBase','PresentationFramework','PresentationCore','UIAutomationClient','UIAutomationTypes') | ForEach-Object {"/reference:$net\WPF\$_.dll"}
$opts=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/reference:System.Management.dll','/reference:System.Web.Extensions.dll','/reference:System.Xaml.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll')+$refs
if($Adapters){
 $opts+='/define:FIXTURES','/target:exe','/main:TaskLight.AdapterChecks',"/out:$Destination\AdapterChecks.exe"
 $sources=@((Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName) + @("$PSScriptRoot\tests\Adapters.cs")
}elseif($Smoke){
 $opts+='/target:exe','/main:TaskLight.Host',"/win32icon:$PSScriptRoot\icon.ico","/out:$Destination\Smoke.exe"
 $sources=@((Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName) + @("$PSScriptRoot\tests\Smoke.cs")
}elseif($Check){
 $opts+='/define:CHECKS','/target:exe',"/out:$Destination\Check.exe"
 $sources=@('Core.cs','Sources.cs','Desktop.cs','Extra.cs','TraeInstances.cs','Navigation.cs','ReadState.cs','Checks.cs','Agents.cs','AgentSources.cs','DshVisits.cs','LocalViews.cs') | ForEach-Object {Join-Path $PSScriptRoot $_}
}else{
 $opts+='/target:winexe',"/win32icon:$PSScriptRoot\icon.ico","/out:$Destination\TaskLight.exe"
 $sources=(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName
}
& "$net\csc.exe" @opts @sources
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
if(Test-Path "$PSScriptRoot\libzstd.dll"){Copy-Item "$PSScriptRoot\libzstd.dll","$PSScriptRoot\Zstd-LICENSE.txt" -Destination $Destination -Force}

param([switch]$Fixture)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
New-Item -Type Directory -Force dist | Out-Null
$flags = @("/out:dist\Yiqiao.exe")
if ($Fixture) { $flags = @("/define:FIXTURE","/out:dist\Fixture.exe") }
& "$fx\csc.exe" @flags /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Web.Extensions.dll /r:System.Xaml.dll /r:"$fx\WPF\WindowsBase.dll" /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\PresentationFramework.dll" /resource:src\upstream\stage_one_input.md,stage_one_input.md /resource:src\upstream\stage_one_system.md,stage_one_system.md /resource:src\upstream\LICENSE,Codex.LICENSE /resource:src\upstream\NOTICE,Codex.NOTICE /resource:src\Window.xaml,Window.xaml src\*.cs
if ($LASTEXITCODE) { throw 'Build failed' }

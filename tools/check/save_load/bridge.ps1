# 離線測試時光機的存、讀檔（Windows PowerShell 5.1）。只讀遊戲檔案，不會動到遊戲或存檔。
# 用法：powershell -ExecutionPolicy Bypass -File tools\check\save_load\bridge.ps1 [-Mod <LOM_TimeMachine.dll>] [-Old <1.0.6001.0 以前的時光機存檔>]
param(
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\LegendOfMortal',
    [string]$Mod = (Join-Path $PSScriptRoot '..\..\..\TimeMachine\bin\Release\LOM_TimeMachine.dll'),
    [string]$Old = ''
)
$Mod = (Resolve-Path $Mod).Path
if ($Old) { $Old = (Resolve-Path $Old).Path }
$dir = Join-Path $env:TEMP ('lom_bridge_' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $dir)
$stub = Join-Path $dir 'Mortal.Core.dll'
$c = Join-Path $Game 'BepInEx\core\Mono.Cecil.dll'
[void][Reflection.Assembly]::LoadFrom($c)
Add-Type -Path (Join-Path $PSScriptRoot 'Bridge.cs') -ReferencedAssemblies $c, 'System.Core'
[Bridge]::Init($Game)
try { [Bridge]::MakeStub($stub); [Bridge]::Test($stub, $Mod, $Old) }
catch { $e = $_.Exception; while ($e.InnerException) { $e = $e.InnerException }; 'ERR ' + $e.ToString(); exit 1 }

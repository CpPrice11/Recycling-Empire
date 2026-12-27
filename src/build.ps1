param(
 [string]$Game = "",
 [string]$Out = "",
 [switch]$NoOut
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
if (!$Game) {
 if (Test-Path "$root\game.path") { $Game = (Get-Content "$root\game.path" -Raw).Trim() }
 else { $Game = $env:KOTAMON_GAME }
}
if (!(Test-Path "$Game\Kotamon.exe")) { throw "Kotamon.exe not found in $Game" }
$cscCandidates = @(
 "$root\tools\roslyn\csc.exe",
 "C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
 "C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
 "$env:KOTAMON_AUDIT\roslyn\toolset-4.8.0\tasks\net472\csc.exe"
)
$csc = $cscCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (!$csc) { throw "csc.exe not found" }
$files = @("Empire.cs","BagGear.cs","Gloves.cs","SkillTree.cs","Catalog.cs","Plugin.cs","Tablet.cs","Models.cs","MenuIntegration.cs","EmpireSaves.cs","EmpireMode.cs","AlbumArtwork.cs","HudArt.cs","CardLanguage.cs","NativeDlcAudit.cs","QuickEditionSwitch.cs","UiLocale.cs")
$refs = @()
foreach ($dir in @("$Game\dotnet", "$Game\BepInEx\core", "$Game\BepInEx\interop")) {
 foreach ($f in Get-ChildItem $dir -Filter *.dll) {
  try { [void][Reflection.AssemblyName]::GetAssemblyName($f.FullName); $refs += $f.FullName } catch {}
 }
}
$build = Join-Path $PSScriptRoot "obj"
New-Item -ItemType Directory -Force $build | Out-Null
$artDir = Join-Path $build "hud"
$artExe = Join-Path $build "GenerateHud.exe"
$framework = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& $csc -nologo -target:exe -optimize+ "-out:$artExe" "-r:$framework\System.Drawing.dll" (Join-Path $PSScriptRoot "art\GenerateHud.cs")
if ($LASTEXITCODE -ne 0) { throw "HUD art generator did not compile" }
& $artExe $artDir
if ($LASTEXITCODE -ne 0) { throw "HUD art generation failed" }
$artResources = @(Get-ChildItem -LiteralPath $artDir -File -Filter *.png | Where-Object Name -notlike '*preview.png' | Sort-Object Name)
if ($artResources.Count -ne 53) { throw "HUD art sprite count mismatch: $($artResources.Count)" }
$pluginSource=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "Plugin.cs"))
$pluginVer=[regex]::Match($pluginSource,'internal const string Version\s*=\s*"(?<ver>\d+\.\d+\.\d+)"')
$attributeVer=[regex]::Match($pluginSource,'\[BepInPlugin\("ua\.kotamon\.expanded","Recycling Empire","(?<ver>\d+\.\d+\.\d+)"\)\]')
if(!$pluginVer.Success -or !$attributeVer.Success -or $pluginVer.Groups['ver'].Value -ne $attributeVer.Groups['ver'].Value){throw "Plugin version constants disagree"}
if (!$Out) { $Out = Join-Path $root ("KotamonExpanded-"+$pluginVer.Groups['ver'].Value+".dll") }
if (![IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $root $Out }
$rsp = @("-nologo","-target:library","-langversion:latest","-optimize+","-deterministic","-utf8output","-nowarn:1701,1702","-out:`"$Out`"")
$rsp += ($refs | Sort-Object -Unique | ForEach-Object { "-r:`"$_`"" })
$rsp += ($artResources | ForEach-Object { '-resource:"' + $_.FullName + '",hud.' + $_.Name })
$rsp += ('-resource:"' + (Join-Path $PSScriptRoot "ui.locale.txt") + '",ui.locale')
$rsp += ($files | ForEach-Object { "`"$(Join-Path $PSScriptRoot $_)`"" })
$rspFile = Join-Path $build "plugin.rsp"
[IO.File]::WriteAllLines($rspFile, $rsp, [Text.Encoding]::UTF8)
& $csc "@$rspFile"
if ($LASTEXITCODE -ne 0 -or !(Test-Path $Out)) { throw "Build failed ($LASTEXITCODE)" }
$hooks = (Select-String -Path (Join-Path $PSScriptRoot "Plugin.cs") -Pattern '^\s*Hook\(typeof\(' | Measure-Object).Count
"OK $Out ($((Get-Item $Out).Length) bytes, $hooks hooks in source)"

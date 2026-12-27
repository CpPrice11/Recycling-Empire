param(
 [string]$Out = "",
 [string]$ModDll = "",
 [string]$Loader = "",
 [string]$Audit = $env:KOTAMON_AUDIT,
 [switch]$NoOut
)
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot
$root = Split-Path $here
$source=[IO.File]::ReadAllText((Join-Path $here "Manager.cs"))
$match=[regex]::Match($source,'internal const string ModVersion\s*=\s*"(?<ver>\d+\.\d+\.\d+)"')
if(!$match.Success){throw "Manager ModVersion not found"}
$version=$match.Groups['ver'].Value
$managerMatch=[regex]::Match($source,'internal const string ManagerVersion\s*=\s*"(?<ver>\d+\.\d+\.\d+)"')
if(!$managerMatch.Success){throw 'ManagerVersion not found'}
$managerVersion=$managerMatch.Groups['ver'].Value
if (!$Out) { $Out = Join-Path $root ("KotamonManager-"+$managerVersion+".exe") }
if (!$ModDll) { $ModDll = Join-Path $root ("KotamonExpanded-"+$version+".dll") }
if (!$Loader) { $Loader = Join-Path $here "resources\loader.zip" }
$csc = Join-Path $Audit "roslyn\toolset-4.8.0\tasks\net472\csc.exe"
if (!(Test-Path $csc)) { throw "csc.exe not found: $csc" }
if (!(Test-Path $ModDll)) { throw "Mod DLL not found: $ModDll (build src\build.ps1 first)" }

# Match the same version detector used by the launcher during installation.
$detected=[regex]::Match([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $ModDll).Path)),'0\.\d+\.\d+')
if(!$detected.Success -or $detected.Value -ne $version){throw "Refusing mismatched plugin: manager expects $version, DLL reports $($detected.Value)"}
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$names = @("mscorlib.dll","System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll","System.IO.Compression.dll","System.IO.Compression.FileSystem.dll")
$refs = @()
foreach ($n in $names) {
 $p = Join-Path $fw $n
 if (!(Test-Path $p)) { throw "Framework assembly not found: $p" }
 $refs += "-r:`"$p`""
}
$obj = Join-Path $here "obj"
New-Item -ItemType Directory -Force $obj | Out-Null
$art=Join-Path $obj "BrandArt.exe"
& $csc -nologo -target:exe -optimize+ "-out:$art" "-r:$fw\System.Drawing.dll" (Join-Path $here "BrandArt.cs")
if($LASTEXITCODE -ne 0){throw "Brand art generator failed"}
& $art $obj
if($LASTEXITCODE -ne 0){throw "Icon generation failed"}
$icon=Join-Path $obj "launcher.ico"
$logo=Join-Path $obj "launcher-icon.png"
$rsp = @("-nologo","-target:winexe","-langversion:latest","-optimize+","-deterministic","-utf8output","-nowarn:1701,1702,8600,8602,8618","-out:`"$Out`"") + $refs + @(
 ('-win32icon:"' + $icon + '"'),
 ('-resource:"' + $icon + '",brandIcon'),
 ('-resource:"' + $logo + '",brandLogo'),
 ('"' + (Join-Path $here 'LauncherArt.cs') + '"'),
 "-resource:`"$ModDll`",mod",
 "`"$(Join-Path $here 'Manager.cs')`"",
 ('"' + (Join-Path $here 'UpdateClient.cs') + '"'),
 ('"' + (Join-Path $root 'src\UiLocale.cs') + '"'),
 ('-resource:"' + (Join-Path $root 'src\ui.locale.txt') + '",ui.locale')
)
$rspFile = Join-Path $obj "manager.rsp"
[IO.File]::WriteAllLines($rspFile, $rsp, [Text.Encoding]::UTF8)
& $csc "@$rspFile"
if ($LASTEXITCODE -ne 0 -or !(Test-Path $Out)) { throw "Manager build failed ($LASTEXITCODE)" }
"OK $Out ($((Get-Item $Out).Length) bytes)"

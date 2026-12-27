param([string]$Audit = $env:KOTAMON_AUDIT)
$ErrorActionPreference = "Stop"
$repo = Split-Path $PSScriptRoot
$csc = Join-Path $Audit "roslyn\toolset-4.8.0\tasks\net472\csc.exe"
if (!(Test-Path $csc)) { throw "csc.exe not found: $csc" }
$refs = Get-ChildItem (Join-Path $Audit "refpack\extracted\ref\net6.0") -Filter *.dll | ForEach-Object { "-r:`"$($_.FullName)`"" }
$bin = Join-Path $PSScriptRoot "bin"
New-Item -ItemType Directory -Force $bin | Out-Null
$out = Join-Path $bin "ExpandedTests.dll"
$rsp = @("-nologo","-target:exe","-langversion:latest","-optimize+","-deterministic","-utf8output","-nowarn:1701,1702,8600,8602,8618","-out:`"$out`"") + $refs + @(
 ('"' + (Join-Path $repo 'src\UiLocale.cs') + '"'),
 ('-resource:"' + (Join-Path $repo 'src\ui.locale.txt') + '",ui.locale'),
 "`"$(Join-Path $repo 'src\Empire.cs')`"",
 ('"' + (Join-Path $repo 'src\BagGear.cs') + '"'),
 ('"' + (Join-Path $repo 'src\Gloves.cs') + '"'),
 ('"' + (Join-Path $repo 'src\SkillTree.cs') + '"'),
 ('"' + (Join-Path $repo 'src\EmpireSaves.cs') + '"'),
 "`"$(Join-Path $PSScriptRoot 'RunTests.cs')`""
)
$rspFile = Join-Path $bin "tests.rsp"
[IO.File]::WriteAllLines($rspFile, $rsp, [Text.Encoding]::UTF8)
& $csc "@$rspFile"
if ($LASTEXITCODE -ne 0) { throw "Test compile failed ($LASTEXITCODE)" }
$rc = '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.0"},"rollForward":"LatestMajor"}}'
[IO.File]::WriteAllText((Join-Path $bin "ExpandedTests.runtimeconfig.json"), $rc, (New-Object Text.UTF8Encoding($false)))
& dotnet $out
if ($LASTEXITCODE -ne 0) { throw "Tests failed ($LASTEXITCODE)" }

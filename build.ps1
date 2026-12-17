$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 .NET Framework 编译器: $csc" }
$outDir = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$out = Join-Path $outDir 'SubtitleBlocker.exe'
$src = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /unsafe+ "/win32manifest:$(Join-Path $root 'src\app.manifest')" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll "/out:$out" $src
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }
Write-Host "已生成: $out"

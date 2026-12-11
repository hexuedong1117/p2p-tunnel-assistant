# Build P2PTunnel.exe and the installer.
# Requires Windows and the .NET Framework 4.x C# compiler.

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$ref = 'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1'

if (-not (Test-Path -LiteralPath $csc)) { throw "找不到 csc.exe：$csc" }
if (-not (Test-Path -LiteralPath $ref)) { throw "找不到 .NET Framework 4.8.1 引用程序集：$ref" }

New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null

& $csc /nologo /noconfig /target:winexe /platform:anycpu /optimize+ `
  "/out:$root\dist\P2PTunnel.exe" `
  "/win32icon:$root\assets\app.ico" `
  "/resource:$root\assets\AppLogo.png,AppLogo.png" `
  "/r:$ref\System.dll" `
  "/r:$ref\System.Core.dll" `
  "/r:$ref\System.Windows.Forms.dll" `
  "/r:$ref\System.Drawing.dll" `
  "/r:$ref\System.Management.dll" `
  "/r:$ref\System.Web.Extensions.dll" `
  "$root\src\P2PTunnel.cs"

& $csc /nologo /noconfig /target:winexe /platform:anycpu /optimize+ `
  "/out:$root\dist\P2P-Tunnel-Assistant-Setup-v2.3.5.exe" `
  "/win32icon:$root\assets\app.ico" `
  "/resource:$root\dist\P2PTunnel.exe,app.exe" `
  "/resource:$root\dist\frpc.exe,frpc.exe" `
  "/r:$ref\System.dll" `
  "/r:$ref\System.Core.dll" `
  "/r:$ref\System.Windows.Forms.dll" `
  "/r:$ref\System.Drawing.dll" `
  "$root\src\Setup.cs"

Write-Host '构建完成：dist\P2PTunnel.exe，dist\P2P-Tunnel-Assistant-Setup-v2.3.5.exe'

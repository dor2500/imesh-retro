# Builds dist\iMesh-Retro.exe (one self-contained file, no .NET needed) and dist\iMesh-Retro-Setup.exe (needs Inno Setup 6.7).
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet publish iMesh-Retro.csproj -c Release -r win-x64 --self-contained true -o dist `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none
if ($LASTEXITCODE) { throw 'build failed' }
Get-ChildItem dist -Exclude iMesh-Retro.exe | Remove-Item -Recurse -Force -Confirm:$false
if ($Test) {
  $p = Start-Process dist\iMesh-Retro.exe -ArgumentList '--selftest', '--out', 'selftest' -Wait -PassThru
  Get-Content selftest\log.txt; exit $p.ExitCode
}
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($iscc) {
  $version = ([xml](Get-Content iMesh-Retro.csproj)).Project.PropertyGroup.Version
  & $iscc /Qp "/DAppVersion=$version" installer\imesh.iss; if ($LASTEXITCODE) { throw 'installer failed' }
} else { Write-Warning 'Inno Setup 6 is missing, so the installer was not built.' }
Get-Item dist\*.exe | Select-Object Name, Length

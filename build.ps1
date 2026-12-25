# Builds dist\iMesh-Retro.exe: one self-contained file, no installation and no .NET needed.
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
Get-Item dist\iMesh-Retro.exe | Select-Object Name, Length

$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
  New-Item -ItemType Directory -Force -Path work | Out-Null
  & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /d:TEST /optimize+ /win32manifest:app.manifest /out:work\Tests.exe Engine.cs Tests.cs
  if($LASTEXITCODE){throw 'Test compilation failed'}
  & .\work\Tests.exe
  if($LASTEXITCODE){throw 'Tests failed'}
} finally { Pop-Location }

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    dotnet test DisplayControl.Tests -c Release
    if ($LASTEXITCODE) { throw 'Falha nos testes.' }
    dotnet publish DisplayControl.App -c Release -r win-x64 --self-contained false -p:DebugType=None -o artifacts/win-x64
    if ($LASTEXITCODE) { throw 'Falha na publicação.' }
    makensis /INPUTCHARSET UTF8 Installer\DisplayControl.nsi
    if ($LASTEXITCODE) { throw 'Falha no instalador NSIS.' }
} finally {
    Pop-Location
}

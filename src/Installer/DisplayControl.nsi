Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!define VERSION "0.2.2"
!define PRODUCT "Display Control"
!define UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\DisplayControl"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!define PAYLOAD "..\artifacts\win-x64"
Name "${PRODUCT}"
OutFile "..\artifacts\DisplayControl-Setup-${VERSION}-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\DisplayControl"
RequestExecutionLevel user
SetCompressor /SOLID lzma
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "0.2.2.0"
VIAddVersionKey "ProductName" "${PRODUCT}"
VIAddVersionKey "FileDescription" "Instalação de Display Control"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Display Control"
!define MUI_ICON "..\DisplayControl.App\Display.ico"
!define MUI_UNICON "..\DisplayControl.App\Display.ico"
!define MUI_WELCOMEPAGE_TITLE "Display Control ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Controlo de monitores e perfis para Windows 11 x64.$\r$\n$\r$\nA aplicação fica disponível no menu Iniciar da tua conta. Os perfis guardados são mantidos durante as atualizações e após a desinstalação.$\r$\n$\r$\nRequer o .NET Desktop Runtime 10 x64."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\DisplayControl.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Display Control"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Portuguese"

!macro CheckRunning EventName
  System::Call 'kernel32::OpenEventW(i 0x100000, i 0, w "Local\${EventName}") p.r0'
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_OK|MB_ICONEXCLAMATION "Fecha o Display Control através da opção Sair no ícone junto ao relógio. Depois, volta a executar este assistente." /SD IDOK
    Abort
  ${EndIf}
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "É necessário o Windows de 64 bits." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  SetShellVarContext current
  !insertmacro CheckRunning "DisplayControl.Show"
  !insertmacro CheckRunning "DisplayControl.Demo.Show"
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\DisplayControl"
  ReadRegStr $1 HKLM "SOFTWARE\dotnet\Setup\InstalledVersions\x64" "InstallLocation"
  ${If} $1 == ""
    StrCpy $1 "$PROGRAMFILES64\dotnet"
  ${EndIf}
  FindFirst $2 $3 "$1\shared\Microsoft.WindowsDesktop.App\10.*"
  ${DoWhile} $3 != ""
    IfFileExists "$1\shared\Microsoft.WindowsDesktop.App\$3\PresentationFramework.dll" ready
    FindNext $2 $3
  ${Loop}
  FindClose $2
  MessageBox MB_YESNO|MB_ICONINFORMATION "Não foi encontrado o .NET Desktop Runtime 10 x64. Queres abrir a página da Microsoft? Instala o Desktop Runtime e volta a executar este assistente." /SD IDNO IDNO stop
  ExecShell "open" "https://dotnet.microsoft.com/en-us/download/dotnet/10.0"
  stop:
  Abort
  ready:
  FindClose $2
FunctionEnd

Section "Display Control"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${PAYLOAD}\DisplayControl.exe"
  File "${PAYLOAD}\DisplayControl.dll"
  File "${PAYLOAD}\DisplayControl.Core.dll"
  File "${PAYLOAD}\DisplayControl.Windows.dll"
  File "${PAYLOAD}\DisplayControl.deps.json"
  File "${PAYLOAD}\DisplayControl.runtimeconfig.json"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Display Control.lnk" "$INSTDIR\DisplayControl.exe"
  WriteRegStr HKCU "${UNINSTALL}" "DisplayName" "${PRODUCT}"
  WriteRegStr HKCU "${UNINSTALL}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL}" "DisplayIcon" "$INSTDIR\DisplayControl.exe"
  WriteRegStr HKCU "${UNINSTALL}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINSTALL}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL}" "NoRepair" 1
SectionEnd

Function un.onInit
  SetRegView 64
  SetShellVarContext current
  !insertmacro CheckRunning "DisplayControl.Show"
  !insertmacro CheckRunning "DisplayControl.Demo.Show"
FunctionEnd

Section "Uninstall"
  ReadRegStr $0 HKCU "${RUN}" "DisplayControl"
  ${If} $0 == '"$INSTDIR\DisplayControl.exe" --background'
    DeleteRegValue HKCU "${RUN}" "DisplayControl"
  ${EndIf}
  Delete "$SMPROGRAMS\Display Control.lnk"
  Delete "$INSTDIR\DisplayControl.exe"
  Delete "$INSTDIR\DisplayControl.dll"
  Delete "$INSTDIR\DisplayControl.Core.dll"
  Delete "$INSTDIR\DisplayControl.Windows.dll"
  Delete "$INSTDIR\DisplayControl.deps.json"
  Delete "$INSTDIR\DisplayControl.runtimeconfig.json"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL}"
SectionEnd

Unicode true
!include "MUI2.nsh"
!ifndef BUILD_DIR
  !error "Pass /DBUILD_DIR=absolute-artifacts-directory"
!endif
!ifndef OUTPUT_EXE
  !define OUTPUT_EXE "MizanCRM-Setup.exe"
!endif
Name "Mizan CRM"
OutFile "${OUTPUT_EXE}"
InstallDir "$LOCALAPPDATA\Programs\MizanCRM"
RequestExecutionLevel user
SetCompressor /SOLID lzma
!define MUI_ICON "..\branding\mizan.ico"
!define MUI_UNICON "..\branding\mizan.ico"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Arabic"

Section "Mizan CRM" SEC_CLIENT
  SetOutPath "$INSTDIR\client"
  File /r "${BUILD_DIR}/client/*"
  SetOutPath "$INSTDIR\server"
  File /r "${BUILD_DIR}/server/*"
  SetOutPath "$INSTDIR"
  File "${BUILD_DIR}/start-local-server.cmd"
  File "${BUILD_DIR}/start-lan-server.cmd"
  File "${BUILD_DIR}/README-AR.md"
  CreateShortcut "$DESKTOP\Mizan CRM.lnk" "$INSTDIR\client\Crm.Desktop.exe" "" "$INSTDIR\client\mizan.ico"
  CreateDirectory "$SMPROGRAMS\Mizan CRM"
  CreateShortcut "$SMPROGRAMS\Mizan CRM\Mizan CRM.lnk" "$INSTDIR\client\Crm.Desktop.exe"
  CreateShortcut "$SMPROGRAMS\Mizan CRM\Server - Setup.lnk" "$INSTDIR\start-local-server.cmd"
  CreateShortcut "$SMPROGRAMS\Mizan CRM\Server - LAN.lnk" "$INSTDIR\start-lan-server.cmd"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Mizan CRM\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
SectionEnd

Section "Uninstall"
  Delete "$DESKTOP\Mizan CRM.lnk"
  Delete "$SMPROGRAMS\Mizan CRM\Mizan CRM.lnk"
  Delete "$SMPROGRAMS\Mizan CRM\Server - Setup.lnk"
  Delete "$SMPROGRAMS\Mizan CRM\Server - LAN.lnk"
  Delete "$SMPROGRAMS\Mizan CRM\Uninstall.lnk"
  RMDir "$SMPROGRAMS\Mizan CRM"
  RMDir /r "$INSTDIR\client"
  RMDir /r "$INSTDIR\server"
  Delete "$INSTDIR\start-local-server.cmd"
  Delete "$INSTDIR\start-lan-server.cmd"
  Delete "$INSTDIR\README-AR.md"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  ; Business databases and configuration under AppData are deliberately preserved.
SectionEnd

; The one file that a customer opens. It copies the program, and asks Windows to run it as a service, to let it through the firewall for
; private networks, and to show it in the start menu. Everything that decides something is in the program itself.
; It is built by tools/build_setup.sh, which names KIND, VERSION, STAGE, TARGET, SIGN and COMPRESSION, and
; from src/Businesses/*/Edition.props PRODUCT, NAME, PORTS, DEMO_PORT and ICON. Each edition has its own, so two can be on one computer.

Unicode true
ManifestDPIAware true
RequestExecutionLevel admin
SetCompressor /SOLID ${COMPRESSION}

!include MUI2.nsh
!include LogicLib.nsh
!include WinVer.nsh
!include x64.nsh
!include FileFunc.nsh

!define PROGRAM "${PRODUCT}.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${NAME}"

; Windows accounts by their numbers, because their names depend on the language: the system, managers of the computer, and local services.
!define SYSTEM "*S-1-5-18"
!define MANAGERS "*S-1-5-32-544"
!define SERVICES "*S-1-5-19"

Name "${PRODUCT}"
OutFile "${TARGET}"
InstallDir "$PROGRAMFILES64\${PRODUCT}"
BrandingText "${PRODUCT} ${VERSION}"
ShowInstDetails nevershow
ShowUninstDetails nevershow

VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${PRODUCT}"
VIAddVersionKey "FileDescription" "${PRODUCT} Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "${PRODUCT}"

; The copy beside the packed folder is only for tools/check_setup.py.
!uninstfinalize '"${SIGN}" "%1" && cp "%1" "${STAGE}-uninstaller.exe"'
!finalize '"${SIGN}" "%1"'

!define MUI_ABORTWARNING
!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_WELCOMEPAGE_TITLE "${PRODUCT} ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "This makes this computer the main computer of your business. Tablets, phones and kitchen screens connect to it over Wi-Fi, and need no installation.$\r$\n$\r$\nIf ${PRODUCT} is here already, it is brought to this version. All records stay."
!define MUI_FINISHPAGE_TITLE "Everything is ready"
!define MUI_FINISHPAGE_TEXT "${PRODUCT} runs now, and starts by itself with the computer."
; Setup may change Windows, and the app should not. Opened by the desktop, it has only the rights of the person.
!define MUI_FINISHPAGE_RUN "$WINDIR\explorer.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS '$\"$INSTDIR\${PROGRAM}$\"'
!define MUI_FINISHPAGE_RUN_TEXT "Open ${PRODUCT}"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro Do COMMAND
  nsExec::ExecToLog '${COMMAND}'
  Pop $0
!macroend

; Windows does not replace or delete a program that is open. The service has ended by then, so whatever still runs is an open app.
!macro StopEverything ID
  DetailPrint "Stopping the system"
  !insertmacro Do '"$SYSDIR\net.exe" stop "${PRODUCT}"'
  again_${ID}:
  !insertmacro Do '"$SYSDIR\cmd.exe" /c tasklist /FI "IMAGENAME eq ${NAME}.exe" /NH | find /I "${NAME}.exe"'
  StrCmp $0 "0" 0 closed_${ID}
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Please close ${PRODUCT} on this computer first." /SD IDCANCEL IDRETRY again_${ID}
  !insertmacro Do '"$SYSDIR\net.exe" start "${PRODUCT}"'
  Abort
  closed_${ID}:
!macroend

!macro Begin
  SetRegView 64
  SetShellVarContext all
!macroend

Function .onInit
  !insertmacro Begin
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "${PRODUCT} needs Windows 10 or Windows 11."
    Abort
  ${EndIf}
  !if "${KIND}" == "arm64"
    ${IfNot} ${IsNativeARM64}
      MessageBox MB_OK|MB_ICONSTOP "This file is for computers with an ARM processor. Please use the one that ends with x64."
      Abort
    ${EndIf}
  !else
    ${IfNot} ${RunningX64}
      MessageBox MB_OK|MB_ICONSTOP "${PRODUCT} needs a 64-bit Windows."
      Abort
    ${EndIf}
  !endif
FunctionEnd

Function un.onInit
  !insertmacro Begin
FunctionEnd

Section "Install"
  !insertmacro StopEverything install

  SetOutPath "$INSTDIR"
  File "${STAGE}/${PROGRAM}"
  SetOutPath "$INSTDIR\versions\${VERSION}"
  File /r "${STAGE}/versions/${VERSION}/*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; The service has few rights. It may write new versions, but not change the launcher that checks them. Only it and managers see the records.
  CreateDirectory "$APPDATA\${NAME}"
  !insertmacro Do '"$SYSDIR\icacls.exe" "$INSTDIR\versions" /grant "${SERVICES}:(OI)(CI)M"'
  !insertmacro Do '"$SYSDIR\icacls.exe" "$APPDATA\${NAME}" /inheritance:r /grant "${SYSTEM}:(OI)(CI)F" "${MANAGERS}:(OI)(CI)F" "${SERVICES}:(OI)(CI)F"'

  ; Over an earlier version, this tries the new one with the real records, and goes back if it does not start.
  DetailPrint "Preparing the records"
  !insertmacro Do '"$INSTDIR\${PROGRAM}" --use ${VERSION}'
  StrCpy $1 $0

  ; The first line does nothing if the service is there already, and the second one brings an old one up to date.
  !insertmacro Do '"$SYSDIR\sc.exe" create "${PRODUCT}" binPath= "\"$INSTDIR\${PROGRAM}\" --service" obj= "NT AUTHORITY\LocalService" start= auto'
  !insertmacro Do '"$SYSDIR\sc.exe" config "${PRODUCT}" binPath= "\"$INSTDIR\${PROGRAM}\" --service" obj= "NT AUTHORITY\LocalService" start= auto'
  !insertmacro Do '"$SYSDIR\sc.exe" description "${PRODUCT}" "Keeps orders, payments and printers of this business running, also when nobody is signed in to Windows."'
  !insertmacro Do '"$SYSDIR\sc.exe" failure "${PRODUCT}" reset= 86400 actions= restart/5000/restart/30000/restart/60000'
  ; The usual rights, and people at this computer (IU) may also start (RP) and stop (WP) it, for the control panel.
  !insertmacro Do '"$SYSDIR\sc.exe" sdset "${PRODUCT}" "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWRPWPLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)"'

  ; Only for networks that Windows calls private. Nothing listens there before a manager shares the program. The first port only
  ; offers the certificate for the second one, which is encrypted. Two more are for the test database of a business that is live, and two for
  ; the demonstration, so that it can be open beside the real business.
  !insertmacro Do '"$SYSDIR\netsh.exe" advfirewall firewall delete rule name="${PRODUCT}"'
  !insertmacro Do '"$SYSDIR\netsh.exe" advfirewall firewall add rule name="${PRODUCT}" dir=in action=allow protocol=TCP localport=${PORTS} profile=private,domain'

  CreateShortcut "$SMPROGRAMS\${PRODUCT}.lnk" "$INSTDIR\${PROGRAM}"
  CreateShortcut "$SMPROGRAMS\${PRODUCT} Demonstration.lnk" "$INSTDIR\${PROGRAM}" "--demo --address http://127.0.0.1:${DEMO_PORT}"
  CreateShortcut "$DESKTOP\${PRODUCT}.lnk" "$INSTDIR\${PROGRAM}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayName" "${PRODUCT}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "Publisher" "${PRODUCT}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${PROGRAM}"
  WriteRegStr HKLM "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $2 $3 $4
  WriteRegDWORD HKLM "${UNINSTALL_KEY}" "EstimatedSize" $2

  DetailPrint "Starting the system"
  !insertmacro Do '"$SYSDIR\net.exe" start "${PRODUCT}"'
  ${If} $1 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Version ${VERSION} is not used on this computer. The version before goes on with all records. Our support finds the reason in $APPDATA\${NAME}\logs\launcher.log." /SD IDOK
    SetErrorLevel 1
  ${ElseIf} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Everything is installed, but the system did not start. Please restart the computer. If that does not help, our support finds the reason in $APPDATA\${NAME}\logs\launcher.log." /SD IDOK
    SetErrorLevel 1
  ${EndIf}
SectionEnd

Section "Uninstall"
  !insertmacro StopEverything uninstall
  !insertmacro Do '"$SYSDIR\sc.exe" delete "${PRODUCT}"'
  !insertmacro Do '"$SYSDIR\netsh.exe" advfirewall firewall delete rule name="${PRODUCT}"'
  Delete "$SMPROGRAMS\${PRODUCT}.lnk"
  Delete "$SMPROGRAMS\${PRODUCT} Demonstration.lnk"
  Delete "$DESKTOP\${PRODUCT}.lnk"
  RMDir /r "$INSTDIR\versions"
  Delete "$INSTDIR\${PROGRAM}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKLM "${UNINSTALL_KEY}"

  ; Invoices have to be kept for years, so nothing here ever deletes them.
  MessageBox MB_OK|MB_ICONINFORMATION "The program was removed. All records and backups are still in $APPDATA\${NAME}. If you install it again, it goes on with them." /SD IDOK
SectionEnd

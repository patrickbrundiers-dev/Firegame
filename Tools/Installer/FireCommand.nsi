; Installationsprogramm für Windows. Aufruf aus dem Hauptordner:
;   makensis -NOCD -DVERSION=1.5.0-rc1 -DAUSGABE=Builds/FireCommand-Setup.exe Tools/Installer/FireCommand.nsi
; Installiert nur für den angemeldeten Benutzer und braucht keine Administratorrechte.
Unicode true
!include "MUI2.nsh"

!define NAME "Fire Command"
!define SCHLUESSEL "Software\Microsoft\Windows\CurrentVersion\Uninstall\FireCommand"

Name "${NAME}"
OutFile "${AUSGABE}"
InstallDir "$LOCALAPPDATA\Programs\Fire Command"
InstallDirRegKey HKCU "${SCHLUESSEL}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
ShowInstDetails nevershow

!define MUI_ICON "Tools/Installer/FireCommand.ico"
!define MUI_UNICON "Tools/Installer/FireCommand.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\FireCommand.exe"
!define MUI_FINISHPAGE_RUN_TEXT "${NAME} starten"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "German"

Section "Spiel"
  SetOutPath "$INSTDIR"
  ; Reste einer älteren Version würden sonst neben den neuen Dateien liegen bleiben.
  RMDir /r "$INSTDIR\data_FireCommand_windows_x86_64"
  File /r "Builds/Windows/*"
  WriteUninstaller "$INSTDIR\Deinstallieren.exe"
  CreateShortCut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\FireCommand.exe"
  CreateShortCut "$DESKTOP\${NAME}.lnk" "$INSTDIR\FireCommand.exe"
  WriteRegStr HKCU "${SCHLUESSEL}" "DisplayName" "${NAME}"
  WriteRegStr HKCU "${SCHLUESSEL}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${SCHLUESSEL}" "DisplayIcon" "$INSTDIR\FireCommand.exe"
  WriteRegStr HKCU "${SCHLUESSEL}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${SCHLUESSEL}" "UninstallString" '"$INSTDIR\Deinstallieren.exe"'
  WriteRegStr HKCU "${SCHLUESSEL}" "QuietUninstallString" '"$INSTDIR\Deinstallieren.exe" /S'
  WriteRegDWORD HKCU "${SCHLUESSEL}" "NoModify" 1
  WriteRegDWORD HKCU "${SCHLUESSEL}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  ; Nur eigene Dateien löschen, der Ordner ist frei wählbar. Spielstände liegen woanders und bleiben erhalten.
  RMDir /r "$INSTDIR\data_FireCommand_windows_x86_64"
  Delete "$INSTDIR\FireCommand.exe"
  Delete "$INSTDIR\FireCommand.console.exe"
  Delete "$INSTDIR\Deinstallieren.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${NAME}.lnk"
  Delete "$DESKTOP\${NAME}.lnk"
  DeleteRegKey HKCU "${SCHLUESSEL}"
SectionEnd

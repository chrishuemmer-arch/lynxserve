; LynxServe NSIS Installer Script
; Erstellt: 2026-11-18

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"

; General
Name "LynxServe"
OutFile "LynxServe-Setup.exe"
InstallDir "$PROGRAMFILES64\LynxServe"
InstallDirRegKey HKLM "Software\LynxServe" "InstallDir"
RequestExecutionLevel admin
SetCompressor /SOLID lzma

; UI
!define MUI_ABORTWARNING
!define MUI_ICON "icon.ico"
!define MUI_UNICON "icon.ico"

; Pages
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "German"

; Installer
Section "LynxServe" SEC01
    SectionIn RO
    
    ; Create installation directory
    SetOutPath "$INSTDIR"
    
    ; Copy files
    File /r "publish\*.*"
    
    ; Create desktop shortcut
    CreateShortCut "$DESKTOP\LynxServe.lnk" "$INSTDIR\LynxServe.exe"
    
    ; Create start menu shortcut
    CreateDirectory "$SMPROGRAMS\LynxServe"
    CreateShortCut "$SMPROGRAMS\LynxServe\LynxServe.lnk" "$INSTDIR\LynxServe.exe"
    CreateShortCut "$SMPROGRAMS\LynxServe\Deinstallieren.lnk" "$INSTDIR\uninstall.exe"
    
    ; Register in Add/Remove Programs
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "DisplayName" "LynxServe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "UninstallString" "$INSTDIR\uninstall.exe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "DisplayIcon" "$INSTDIR\LynxServe.exe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "Publisher" "LynxServe"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "DisplayVersion" "1.0.0"
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "NoModify" 1
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe" "NoRepair" 1
    
    ; Register in registry
    WriteRegStr HKLM "Software\LynxServe" "InstallDir" "$INSTDIR"
    WriteRegStr HKLM "Software\LynxServe" "Version" "1.0.0"
    
    ; Create firewall rule
    ExecWait 'netsh advfirewall firewall add rule name="LynxServe" dir=in action=allow protocol=TCP localport=5710'
    
    ; Create uninstaller
    WriteUninstaller "$INSTDIR\uninstall.exe"
SectionEnd

; Uninstaller
Section "Uninstall"
    ; Remove files
    RMDir /r "$INSTDIR"
    
    ; Remove shortcuts
    Delete "$DESKTOP\LynxServe.lnk"
    RMDir /r "$SMPROGRAMS\LynxServe"
    
    ; Remove registry entries
    DeleteRegKey HKLM "Software\LynxServe"
    DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\LynxServe"
    
    ; Remove firewall rule
    ExecWait 'netsh advfirewall firewall delete rule name="LynxServe"'
SectionEnd

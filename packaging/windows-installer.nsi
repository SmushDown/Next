; -*- coding: utf-8 -*-
Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"

!ifndef VERSION
  !define VERSION "1.1.0"
!endif
Name "Next ${VERSION}"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\Next"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 64
ShowInstDetails show
ShowUninstDetails show
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "Next"
VIAddVersionKey /LANG=2052 "FileDescription" "Next Installer"
VIAddVersionKey /LANG=2052 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=2052 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "Next: SmushDown; Task Nest: Govindu Sasanka"

!define MUI_ICON "${SOURCE_DIR}\build\Next.ico"
!define MUI_UNICON "${SOURCE_DIR}\build\Next.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 Next ${VERSION}"
!ifdef NATIVE
!define MUI_WELCOMEPAGE_TEXT "Next 是基于 Task Nest 二次开发的轻量桌面待办应用。$\r$\n$\r$\n原项目：GovinduSasanka/task-nest$\r$\n原作者：Govindu Sasanka，MIT 许可证。$\r$\n$\r$\n本版本复用系统 WebView2 和 .NET Framework 4.8。缺少 WebView2 时会询问是否下载微软运行时。$\r$\n$\r$\n安装前请退出正在运行的 Next。"
!else
!define MUI_WELCOMEPAGE_TEXT "Next 是基于 Task Nest 二次开发的桌面待办应用。$\r$\n$\r$\n原项目：GovinduSasanka/task-nest$\r$\n原作者：Govindu Sasanka$\r$\n许可证：MIT$\r$\n$\r$\n安装前请退出正在运行的 Next。"
!endif
!define MUI_FINISHPAGE_RUN "$INSTDIR\Next.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 Next"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${SOURCE_DIR}\LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var TestMode
Function .onInit
  StrCpy $TestMode "0"
  ${GetParameters} $R0
  ${GetOptions} $R0 "/TESTMODE=" $R1
  ${If} $R1 == "1"
    StrCpy $TestMode "1"
  ${EndIf}
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "此安装包需要 64 位 Windows。" /SD IDOK
    Abort
  ${EndIf}
!ifdef NATIVE
  SetRegView 64
  ReadRegDWORD $R2 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  SetRegView 32
  ${If} $R2 < 528040
    MessageBox MB_OK|MB_ICONSTOP "本版本需要 .NET Framework 4.8。请安装系统更新或安装 .NET Framework 4.8 后重试。" /SD IDOK
    Abort
  ${EndIf}
!endif
FunctionEnd

Section "Next" MainSection
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}\*"
  FileOpen $R0 "$INSTDIR\installed.flag" w
  FileWrite $R0 "Next ${VERSION}$\r$\n"
  FileClose $R0
  WriteUninstaller "$INSTDIR\Uninstall Next.exe"
  ${If} $TestMode != "1"
    CreateDirectory "$SMPROGRAMS\Next"
    CreateShortcut "$DESKTOP\Next.lnk" "$INSTDIR\Next.exe" "" "$INSTDIR\Next.exe" 0
    CreateShortcut "$SMPROGRAMS\Next\Next.lnk" "$INSTDIR\Next.exe" "" "$INSTDIR\Next.exe" 0
    CreateShortcut "$SMPROGRAMS\Next\卸载 Next.lnk" "$INSTDIR\Uninstall Next.exe"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "DisplayName" "Next"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "Publisher" "SmushDown"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "DisplayIcon" "$INSTDIR\Next.exe"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "UninstallString" '$\"$INSTDIR\Uninstall Next.exe$\"'
    WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "NoModify" 1
    WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next" "NoRepair" 1
!ifdef NATIVE
    ExecWait '$\"$INSTDIR\Next.exe$\" --check-runtime' $R2
    ${If} $R2 != 0
      MessageBox MB_YESNO|MB_ICONQUESTION "需要 Microsoft Edge WebView2 运行时。是否现在从微软下载并安装？" /SD IDYES IDNO runtimeSkipped
      ExecWait '$\"$INSTDIR\Next.exe$\" --install-runtime' $R2
      ${If} $R2 != 0
        MessageBox MB_OK|MB_ICONINFORMATION "运行时尚未安装完成。请联网后重新运行安装程序，或安装 Microsoft Edge WebView2 运行时后再启动 Next。" /SD IDOK
      ${EndIf}
      runtimeSkipped:
    ${EndIf}
!endif
  ${EndIf}
SectionEnd

Function un.onInit
  StrCpy $TestMode "0"
  ${GetParameters} $R0
  ${GetOptions} $R0 "/TESTMODE=" $R1
  ${If} $R1 == "1"
    StrCpy $TestMode "1"
  ${EndIf}
FunctionEnd

Section "Uninstall"
  SetShellVarContext current
  ; Delete only the files we installed. Never recursively remove a user profile.
  !include "${UNINSTALL_INCLUDE}"
  Delete "$INSTDIR\installed.flag"
  ${If} $TestMode != "1"
    Delete "$DESKTOP\Next.lnk"
    Delete "$SMPROGRAMS\Next\Next.lnk"
    Delete "$SMPROGRAMS\Next\卸载 Next.lnk"
    RMDir "$SMPROGRAMS\Next"
    DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\SmushDown.Next"
    DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Next"
    ; The application's profile in AppData\Roaming\Next is intentionally kept.
    Delete "$INSTDIR\Uninstall Next.exe"
  ${EndIf}
  RMDir "$INSTDIR"
SectionEnd

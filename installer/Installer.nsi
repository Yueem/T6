Unicode true
ManifestDPIAware true
RequestExecutionLevel user
SetCompressor lzma

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "x64.nsh"
!include "nsDialogs.nsh"
!include "FileFunc.nsh"

!define VERSION "0.4.3"
!define PRODUCT "第六大陸啟動器"
!define PRODUCT_HANS "第六大陆启动器"
!define SETTINGS_KEY "Software\T6LauncherSetup"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\T6Launcher"
!define DESKTOP_LINK "$DESKTOP\$ShortcutTitle.lnk"
!define MENU_DIR "$SMPROGRAMS\$ShortcutTitle"
!define MENU_LINK "${MENU_DIR}\$ShortcutTitle.lnk"
!ifndef INSTALLER_OUTPUT
!define INSTALLER_OUTPUT "../download/T6Launcher-v${VERSION}-Setup-win-x64.exe"
!endif
!ifdef AUTHENTICODE_SIGN
  !ifndef INSTALLER_PAYLOAD
    !error "Set INSTALLER_PAYLOAD to the signed T6Launcher.exe before signing the installer."
  !endif
  !uninstfinalize '${AUTHENTICODE_SIGN} "%1"' = 0
  !finalize '${AUTHENTICODE_SIGN} "%1"' = 0
!endif
!ifndef INSTALLER_PAYLOAD
!define INSTALLER_PAYLOAD "../dist/setup-v${VERSION}/T6Launcher.exe"
!endif

Name "$(SetupProduct)"
BrandingText "T6 Launcher v${VERSION}"
OutFile "${INSTALLER_OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\T6Launcher"
InstallDirRegKey HKCU "${UNINSTALL_KEY}" "InstallLocation"
ShowInstDetails hide
ShowUninstDetails hide
VIProductVersion "${VERSION}.2"
VIAddVersionKey /LANG=1028 "FileDescription" "第六大陸啟動器安裝程式"
VIAddVersionKey /LANG=1028 "ProductName" "${PRODUCT}"
VIAddVersionKey /LANG=1028 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1028 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1028 "LegalCopyright" "第六大陸非官方玩家製作"

Var PreviousInstall
Var RemoveLoginData
Var LoginDataCheckbox
Var LauncherLanguage
Var SimplifiedChoice
Var ShortcutTitle
Var OldShortcutTitle

!macro Stage MESSAGE
  SetDetailsPrint both
  DetailPrint "${MESSAGE}"
  SetDetailsPrint listonly
!macroend

!macro StyleProgress FUNCTION
Function ${FUNCTION}
  StrCpy $0 $mui.InstFilesPage.ProgressBar
  ${If} $0 != 0
    System::Call '*(i, i, i, i) p.r1'
    System::Call 'user32::GetClientRect(p r0, p r1) i.r2'
    ${If} $2 != 0
      System::Call '*$1(i, i, i.r3, i.r4)'
      IntOp $4 $4 * 5
      IntOp $4 $4 / 4
      System::Call 'user32::SetWindowPos(p r0, p 0, i 0, i 0, i r3, i r4, i 0x16)'
    ${EndIf}
    System::Free $1
    System::Call 'uxtheme::SetWindowTheme(p r0, w "", w "")'
    SendMessage $0 ${PBM_SETBARCOLOR} 0 0xC66A08
    SendMessage $0 ${PBM_SETBKCOLOR} 0 0xF5EADC
  ${EndIf}
FunctionEnd
!macroend

!macro CreateManagedShortcut LINK REGVALUE
  ${IfNot} ${FileExists} "${LINK}"
    ClearErrors
    CreateShortCut "${LINK}" "$INSTDIR\T6Launcher.exe" "" "$INSTDIR\T6Launcher.exe" 0 SW_SHOWNORMAL
    ${IfNot} ${Errors}
      GetFileTime "${LINK}" $0 $1
      WriteRegStr HKCU "${UNINSTALL_KEY}" "${REGVALUE}" "$0:$1"
    ${EndIf}
  ${EndIf}
!macroend

!macro RemoveManagedShortcut LINK REGVALUE
  ${If} ${FileExists} "${LINK}"
    ReadRegStr $2 HKCU "${UNINSTALL_KEY}" "${REGVALUE}"
    GetFileTime "${LINK}" $0 $1
    ${If} "$0:$1" == $2
      Delete "${LINK}"
    ${EndIf}
  ${EndIf}
!macroend

!define MUI_ICON "../launcher/Assets/T6.ico"
!define MUI_UNICON "../launcher/Assets/T6.ico"
!define MUI_BGCOLOR "EFF9FF"
!define MUI_TEXTCOLOR "153C61"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "assets/Header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "assets/Sidebar.bmp"
!define MUI_INSTFILESPAGE_COLORS "153C61 F1FAFF"
!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALWAYSSHOW
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "${SETTINGS_KEY}"
!define MUI_LANGDLL_REGISTRY_VALUENAME "Language"
!define MUI_LANGDLL_WINDOWTITLE "第六大陸啟動器 · Setup"
!define MUI_LANGDLL_INFO "選擇安裝程式語言 / 选择安装语言 / Select setup language"

!define MUI_WELCOMEPAGE_TITLE "$(WelcomeTitle)"
!define MUI_WELCOMEPAGE_TEXT "$(WelcomeText)"
!insertmacro MUI_PAGE_WELCOME
!define MUI_LICENSEPAGE_CHECKBOX
!define MUI_LICENSEPAGE_CHECKBOX_TEXT "$(AgreeText)"
!insertmacro MUI_PAGE_LICENSE "$(UsageNotice)"
Page custom LanguagePage LanguagePageLeave
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE VerifyDirectory
!insertmacro MUI_PAGE_DIRECTORY
!define MUI_PAGE_CUSTOMFUNCTION_SHOW ShowInstallProgress
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CloseInstallProgress
!define MUI_INSTFILESPAGE_FINISHHEADER_SUBTEXT "$(InstalledProgress)"
!insertmacro MUI_PAGE_INSTFILES
Page custom FinishPage FinishPageLeave

!insertmacro MUI_UNPAGE_CONFIRM
UninstPage custom un.DataPage un.DataPageLeave
!define MUI_PAGE_CUSTOMFUNCTION_SHOW un.ShowProgress
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "TradChinese"
!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "English"

LicenseLangString UsageNotice ${LANG_TRADCHINESE} "Notice.zh-Hant.txt"
LicenseLangString UsageNotice ${LANG_SIMPCHINESE} "Notice.zh-Hans.txt"
LicenseLangString UsageNotice ${LANG_ENGLISH} "Notice.en.txt"

!macro Copy3 ID Hant Hans English
  LangString ${ID} ${LANG_TRADCHINESE} "${Hant}"
  LangString ${ID} ${LANG_SIMPCHINESE} "${Hans}"
  LangString ${ID} ${LANG_ENGLISH} "${English}"
!macroend

!insertmacro Copy3 AgreeText "我已閱讀並同意使用說明" "我已阅读并同意使用说明" "I have read and agree to the usage notice"
!insertmacro Copy3 SetupProduct "${PRODUCT}" "${PRODUCT_HANS}" "T6 Launcher"
!insertmacro Copy3 LanguageTitle "選擇啟動器語言" "选择启动器语言" "Choose launcher language"
!insertmacro Copy3 LanguageSubtitle "這會套用到啟動器和登入畫面。" "这会应用到启动器和登录画面。" "This language will be used by the launcher and sign-in screens."
!insertmacro Copy3 LaunchText "開啟第六大陸啟動器" "打开第六大陆启动器" "Open T6 Launcher"
!insertmacro Copy3 UnsupportedText "請使用 64 位元 Windows 10 22H2 或 Windows 11。" "请使用 64 位 Windows 10 22H2 或 Windows 11。" "Use 64-bit Windows 10 22H2 or Windows 11."
!insertmacro Copy3 MoveText "這個 Windows 帳戶已有一份安裝。若要搬到新位置，請先解除安裝原本的版本。" "此 Windows 帐户已有安装。如需更换位置，请先卸载原版本。" "This Windows account already has an installation. Uninstall it before choosing a different location."
!insertmacro Copy3 ConflictText "這個資料夾已有啟動器或遊戲元件。請選擇另一個位置。" "此文件夹已有启动器或游戏组件。请选择另一个位置。" "This folder already contains a launcher or game components. Choose another location."
!insertmacro Copy3 SetupError "安裝未完成。請關閉啟動器，並確認目標資料夾可寫入後再試。" "安装未完成。请关闭启动器，并确认目标文件夹可写入后重试。" "Setup could not finish. Close T6 Launcher and check that the destination is writable, then retry."
!insertmacro Copy3 UninstallError "解除安裝未完成。請關閉啟動器與遊戲瀏覽器後再試。" "卸载未完成。请关闭启动器和游戏浏览器后重试。" "Uninstall could not finish. Close the launcher and game browser, then retry."
!insertmacro Copy3 WrongInstall "找不到對應的安裝。請從 Windows 的「已安裝的應用程式」啟動解除安裝。" "找不到对应的安装。请从 Windows 的“已安装的应用”启动卸载。" "The matching installation could not be found. Open the uninstaller from Windows Installed apps."
!insertmacro Copy3 DataTitle "選擇要刪除的資料" "选择要删除的数据" "Choose what to remove"
!insertmacro Copy3 DataSubtitle "解除安裝會移除啟動器與它準備的遊戲瀏覽器。" "卸载会移除启动器及其准备的游戏浏览器。" "Uninstall removes the launcher and the game browser it set up."
!insertmacro Copy3 DataDescription "預設保留加密登入記錄，供日後裝回相同資料夾時使用。" "默认保留加密登录记录，以便日后安装回同一文件夹时使用。" "Your encrypted saved logins are kept by default for reinstalling to the same folder."
!insertmacro Copy3 EraseLogins "同時刪除已儲存的帳號與密碼" "同时删除已保存的账号与密码" "Also delete saved accounts and passwords"
!insertmacro Copy3 WelcomeTitle "歡迎安裝第六大陸啟動器" "欢迎安装第六大陆启动器" "Welcome to T6 Launcher Setup"
!insertmacro Copy3 WelcomeText "請閱讀遊戲元件使用說明，再選擇安裝位置。$\r$\n$\r$\n安裝完成後，可從桌面或開始功能表開啟啟動器。" "请阅读游戏组件使用说明，再选择安装位置。$\r$\n$\r$\n安装完成后，可从桌面或开始菜单打开启动器。" "Review the game component notice and choose where to install the launcher.$\r$\n$\r$\nAfter setup, open T6 Launcher from the desktop or Start menu."
!insertmacro Copy3 FinishTitle "啟動器已安裝完成" "启动器已安装完成" "T6 Launcher is ready"
!insertmacro Copy3 FinishText "第一次按下「開始遊戲」時，啟動器會顯示 360Chrome 和 Flash 的準備進度。" "首次点击“开始游戏”时，启动器会显示 360Chrome 和 Flash 的准备进度。" "The first time you select Start Game, the launcher will show setup progress for 360Chrome and Flash."
!insertmacro Copy3 FinishLater "稍後開啟" "稍后打开" "Open later"
!insertmacro Copy3 FinishLaunchError "無法開啟啟動器。你可以從安裝資料夾開啟 T6Launcher.exe。" "无法打开启动器。可以从安装文件夹打开 T6Launcher.exe。" "Could not open the launcher. You can open T6Launcher.exe from the installation folder."
!insertmacro Copy3 PrepareStep "準備安裝資料夾" "准备安装文件夹" "Prepare the installation folder"
!insertmacro Copy3 ExtractStep "解壓縮啟動器" "解压启动器" "Extract the launcher"
!insertmacro Copy3 RegisterStep "建立捷徑與解除安裝程式" "创建快捷方式和卸载程序" "Create shortcuts and the uninstaller"
!insertmacro Copy3 PrepareProgress "正在準備安裝資料夾…" "正在准备安装文件夹…" "Preparing the installation folder…"
!insertmacro Copy3 ExtractProgress "正在解壓縮啟動器檔案…" "正在解压启动器文件…" "Extracting launcher files…"
!insertmacro Copy3 RegisterProgress "正在建立解除安裝程式與捷徑…" "正在创建卸载程序和快捷方式…" "Creating the uninstaller and shortcuts…"
!insertmacro Copy3 InstalledProgress "安裝完成。請按「下一步」。" "安装完成。请点击“下一步”。" "Installation complete. Select Next."
!insertmacro Copy3 RemovingProgress "正在移除啟動器與遊戲元件…" "正在移除启动器和游戏组件…" "Removing the launcher and game components…"
!insertmacro Copy3 CleaningProgress "正在清理捷徑與 Windows 安裝記錄…" "正在清理快捷方式和 Windows 安装记录…" "Removing shortcuts and the Windows installation entry…"

!insertmacro StyleProgress StyleInstallBar
!insertmacro StyleProgress un.ShowProgress
!include "InstallerPages.nsh"

Function .onInit
  IfSilent 0 +2
    Abort
  SetShellVarContext current
  StrCpy $LANGUAGE "${LANG_TRADCHINESE}"
  !insertmacro MUI_LANGDLL_DISPLAY
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "$(UnsupportedText)"
    Abort
  ${EndIf}
  ReadRegStr $PreviousInstall HKCU "${UNINSTALL_KEY}" "InstallLocation"
  StrCpy $LauncherLanguage "zh-Hant"
  ${If} $PreviousInstall != ""
  ${AndIf} ${FileExists} "$PreviousInstall\.t6-installed"
    ClearErrors
    FileOpen $0 "$PreviousInstall\LauncherLanguage.txt" r
    ${IfNot} ${Errors}
      FileRead $0 $1
      FileClose $0
      ${If} $1 == "zh-Hans"
        StrCpy $LauncherLanguage "zh-Hans"
      ${EndIf}
    ${EndIf}
    ClearErrors
  ${EndIf}
FunctionEnd

Function LanguagePage
  !insertmacro MUI_HEADER_TEXT "$(LanguageTitle)" "$(LanguageSubtitle)"
  nsDialogs::Create 1018
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  ${NSD_CreateRadioButton} 0 8u 100% 16u "繁體中文"
  Pop $1
  ${NSD_CreateRadioButton} 0 30u 100% 16u "简体中文"
  Pop $SimplifiedChoice
  ${If} $LauncherLanguage == "zh-Hans"
    ${NSD_Check} $SimplifiedChoice
  ${Else}
    ${NSD_Check} $1
  ${EndIf}
  nsDialogs::Show
FunctionEnd

Function LanguagePageLeave
  ${NSD_GetState} $SimplifiedChoice $0
  ${If} $0 == ${BST_CHECKED}
    StrCpy $LauncherLanguage "zh-Hans"
  ${Else}
    StrCpy $LauncherLanguage "zh-Hant"
  ${EndIf}
FunctionEnd

Function VerifyDirectory
  GetFullPathName $INSTDIR "$INSTDIR"
  ${If} $PreviousInstall != ""
  ${AndIf} ${FileExists} "$PreviousInstall\.t6-installed"
  ${AndIf} $INSTDIR != $PreviousInstall
    MessageBox MB_ICONEXCLAMATION "$(MoveText)"
    Abort
  ${EndIf}
  ${If} $PreviousInstall == $INSTDIR
  ${AndIf} ${FileExists} "$INSTDIR\.t6-installed"
    Return
  ${EndIf}
  ${If} ${FileExists} "$INSTDIR\T6Launcher.exe"
  ${OrIf} ${FileExists} "$INSTDIR\Uninstall.exe"
  ${OrIf} ${FileExists} "$INSTDIR\.t6-installed"
  ${OrIf} ${FileExists} "$INSTDIR\Browser\."
  ${OrIf} ${FileExists} "$INSTDIR\360cse_13.5.2036.0.exe"
    MessageBox MB_ICONEXCLAMATION "$(ConflictText)"
    Abort
  ${EndIf}
FunctionEnd

Section "T6 Launcher"
  SetShellVarContext current
  StrCpy $InstallPhase 1
  Call UpdateInstallStages
  !insertmacro Stage "$(PrepareProgress)"
  ClearErrors
  SetOutPath "$INSTDIR"
  IfErrors install_failed
  SetOverwrite on
  StrCpy $InstallPhase 2
  Call UpdateInstallStages
  !insertmacro Stage "$(ExtractProgress)"
  File /oname=.t6-launcher.new "${INSTALLER_PAYLOAD}"
  IfErrors install_failed

  System::Call 'kernel32::MoveFileExW(w "$INSTDIR\.t6-launcher.new", w "$INSTDIR\T6Launcher.exe", i 9) i.r0'
  StrCmp $0 0 install_failed
  StrCpy $InstallPhase 3
  Call UpdateInstallStages
  !insertmacro Stage "$(RegisterProgress)"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors install_failed
  FileOpen $1 "$INSTDIR\.t6-installed" w
  IfErrors install_failed
  FileWrite $1 "T6LauncherSetup"
  FileClose $1
  IfErrors install_failed

  FileOpen $1 "$INSTDIR\LauncherLanguage.txt" w
  IfErrors install_failed
  FileWrite $1 "$LauncherLanguage"
  FileClose $1
  IfErrors install_failed

  StrCpy $ShortcutTitle "${PRODUCT}"
  ${If} $LauncherLanguage == "zh-Hans"
    StrCpy $ShortcutTitle "${PRODUCT_HANS}"
  ${EndIf}
  ReadRegStr $OldShortcutTitle HKCU "${UNINSTALL_KEY}" "ShortcutTitle"
  ${If} $OldShortcutTitle != "${PRODUCT_HANS}"
    StrCpy $OldShortcutTitle "${PRODUCT}"
  ${EndIf}
  ${If} $OldShortcutTitle != $ShortcutTitle
    !insertmacro RemoveManagedShortcut "$DESKTOP\$OldShortcutTitle.lnk" "DesktopShortcut"
    !insertmacro RemoveManagedShortcut "$SMPROGRAMS\$OldShortcutTitle\$OldShortcutTitle.lnk" "StartMenuShortcut"
    RMDir "$SMPROGRAMS\$OldShortcutTitle"
    DeleteRegValue HKCU "${UNINSTALL_KEY}" "DesktopShortcut"
    DeleteRegValue HKCU "${UNINSTALL_KEY}" "StartMenuShortcut"
  ${EndIf}

  ClearErrors
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "$ShortcutTitle"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "ShortcutTitle" "$ShortcutTitle"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "LauncherLanguage" "$LauncherLanguage"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "T6 Launcher"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\T6Launcher.exe,0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "EstimatedSize" $0
  IfErrors install_failed

  !insertmacro CreateManagedShortcut "${DESKTOP_LINK}" "DesktopShortcut"
  CreateDirectory "${MENU_DIR}"
  !insertmacro CreateManagedShortcut "${MENU_LINK}" "StartMenuShortcut"
  StrCpy $InstallPhase 4
  Call UpdateInstallStages
  !insertmacro Stage "$(InstalledProgress)"
  SetDetailsPrint both
  Goto install_done

  install_failed:
    Delete "$INSTDIR\.t6-launcher.new"
    MessageBox MB_ICONSTOP "$(SetupError)"
    Abort
  install_done:
SectionEnd

Function un.onInit
  SetShellVarContext current
  !insertmacro MUI_UNGETLANGUAGE
  ReadRegStr $LauncherLanguage HKCU "${UNINSTALL_KEY}" "LauncherLanguage"
  ${If} $LauncherLanguage == "zh-Hans"
    StrCpy $LANGUAGE "${LANG_SIMPCHINESE}"
  ${ElseIf} $LauncherLanguage == "zh-Hant"
    StrCpy $LANGUAGE "${LANG_TRADCHINESE}"
  ${EndIf}
  ReadRegStr $PreviousInstall HKCU "${UNINSTALL_KEY}" "InstallLocation"
  ${If} $PreviousInstall != $INSTDIR
  ${OrIfNot} ${FileExists} "$INSTDIR\.t6-installed"
    MessageBox MB_ICONSTOP "$(WrongInstall)" /SD IDOK
    Abort
  ${EndIf}
  StrCpy $RemoveLoginData ${BST_UNCHECKED}
  ReadRegStr $ShortcutTitle HKCU "${UNINSTALL_KEY}" "ShortcutTitle"
  ${If} $ShortcutTitle != "${PRODUCT_HANS}"
    StrCpy $ShortcutTitle "${PRODUCT}"
  ${EndIf}
FunctionEnd

Function un.DataPage
  !insertmacro MUI_HEADER_TEXT "$(DataTitle)" "$(DataSubtitle)"
  nsDialogs::Create 1018
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  ${NSD_CreateLabel} 0 5u 100% 27u "$(DataDescription)"
  Pop $0
  ${NSD_CreateCheckbox} 0 36u 100% 16u "$(EraseLogins)"
  Pop $LoginDataCheckbox
  ${NSD_SetState} $LoginDataCheckbox $RemoveLoginData
  nsDialogs::Show
FunctionEnd

Function un.DataPageLeave
  ${NSD_GetState} $LoginDataCheckbox $RemoveLoginData
FunctionEnd

Section "Uninstall"
  !insertmacro Stage "$(RemovingProgress)"
  ClearErrors
  Delete "$INSTDIR\T6Launcher.exe"
  IfErrors uninstall_failed
  Delete "$INSTDIR\360cse_13.5.2036.0.exe"
  IfErrors uninstall_failed
  ${If} ${FileExists} "$INSTDIR\Browser\360chrome.exe"
  ${AndIf} ${FileExists} "$INSTDIR\Browser\13.5.2036.0\chrome.dll"
    RMDir /r "$INSTDIR\Browser"
    IfErrors uninstall_failed
  ${EndIf}
  ${If} $RemoveLoginData == ${BST_CHECKED}
    Delete "$INSTDIR\Data\SavedLogins.dat"
    IfErrors uninstall_failed
    RMDir "$INSTDIR\Data"
  ${EndIf}
  !insertmacro Stage "$(CleaningProgress)"
  !insertmacro RemoveManagedShortcut "${DESKTOP_LINK}" "DesktopShortcut"
  !insertmacro RemoveManagedShortcut "${MENU_LINK}" "StartMenuShortcut"
  RMDir "${MENU_DIR}"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  DeleteRegKey HKCU "${SETTINGS_KEY}"
  Delete "$INSTDIR\.t6-installed"
  Delete "$INSTDIR\LauncherLanguage.txt"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  SetDetailsPrint both
  Goto uninstall_done

  uninstall_failed:
    MessageBox MB_ICONSTOP "$(UninstallError)" /SD IDOK
    SetErrorLevel 1
    Abort
  uninstall_done:
SectionEnd

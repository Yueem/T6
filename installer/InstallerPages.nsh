Var InstallPhase
Var PrepareLabel
Var ExtractLabel
Var RegisterLabel
Var InstallArt
Var InstallBitmap
Var FinishArt
Var FinishBitmap
Var LaunchButton
Var LaunchBitmap

!macro ArrangeInstallControl CONTROL X Y WIDTH HEIGHT
  System::Call '*(i ${X}, i ${Y}, i ${WIDTH}, i ${HEIGHT}) p.r1'
  System::Call 'user32::MapDialogRect(p "$mui.InstFilesPage", p r1)'
  System::Call '*$1(i.r2, i.r3, i.r4, i.r5)'
  System::Free $1
  System::Call 'user32::SetWindowPos(p "${CONTROL}", p 0, i r2, i r3, i r4, i r5, i 0x14)'
!macroend

!macro MakeInstallLabel TARGET Y
  System::Call 'user32::CreateWindowExW(i 0, w "Static", w "", i 0x50000000, i 0, i 0, i 0, i 0, p "$mui.InstFilesPage", p 0, p 0, p 0) p.s'
  Pop ${TARGET}
  SendMessage $mui.InstFilesPage.Text ${WM_GETFONT} 0 0 $0
  SendMessage ${TARGET} ${WM_SETFONT} $0 1
  !insertmacro ArrangeInstallControl ${TARGET} 105 ${Y} 194 15
!macroend

!macro SetInstallStage CONTROL INDEX TEXT
  ${If} $InstallPhase > ${INDEX}
    SendMessage ${CONTROL} ${WM_SETTEXT} 0 "STR:✓  ${TEXT}"
    SetCtlColors ${CONTROL} "126647" "EFF9FF"
  ${ElseIf} $InstallPhase == ${INDEX}
    SendMessage ${CONTROL} ${WM_SETTEXT} 0 "STR:●  ${TEXT}"
    SetCtlColors ${CONTROL} "075C9E" "EFF9FF"
  ${Else}
    SendMessage ${CONTROL} ${WM_SETTEXT} 0 "STR:○  ${TEXT}"
    SetCtlColors ${CONTROL} "526F87" "EFF9FF"
  ${EndIf}
!macroend

; Fit a 24-bit bitmap to the control at the current dialog scale.
!macro FitDesignBitmap CONTROL FILE MESSAGE HANDLE
  System::Call '*(i, i, i, i) p.r1'
  System::Call 'user32::GetClientRect(p "${CONTROL}", p r1)'
  System::Call '*$1(i, i, i.r2, i.r3)'
  System::Free $1
  System::Call 'user32::LoadImageW(p 0, w "${FILE}", i 0, i r2, i r3, i 0x10) p.s'
  Pop ${HANDLE}
  ${If} ${HANDLE} != 0
    SendMessage ${CONTROL} ${MESSAGE} 0 ${HANDLE}
  ${EndIf}
!macroend

!macro FreeDesignBitmap CONTROL MESSAGE HANDLE
  ${If} ${HANDLE} != 0
    SendMessage ${CONTROL} ${MESSAGE} 0 0
    System::Call 'gdi32::DeleteObject(p "${HANDLE}")'
    StrCpy ${HANDLE} 0
  ${EndIf}
!macroend

Function ShowInstallProgress
  Call StyleInstallBar
  InitPluginsDir
  File /oname=$PLUGINSDIR\t6-wizard.bmp "assets/Sidebar.bmp"
  SetCtlColors $mui.InstFilesPage "" "EFF9FF"
  SetCtlColors $mui.InstFilesPage.Text "153C61" "EFF9FF"
  !insertmacro ArrangeInstallControl $mui.InstFilesPage.Text 105 4 194 17
  !insertmacro ArrangeInstallControl $mui.InstFilesPage.ProgressBar 105 25 194 14
  !insertmacro ArrangeInstallControl $mui.InstFilesPage.ShowLogButton 105 100 95 14
  !insertmacro ArrangeInstallControl $mui.InstFilesPage.Log 105 100 194 38

  System::Call 'user32::CreateWindowExW(i 0, w "Static", w "", i 0x5000000E, i 0, i 0, i 0, i 0, p "$mui.InstFilesPage", p 0, p 0, p 0) p.s'
  Pop $InstallArt
  !insertmacro ArrangeInstallControl $InstallArt 0 0 91 137
  !insertmacro FitDesignBitmap $InstallArt "$PLUGINSDIR\t6-wizard.bmp" ${STM_SETIMAGE} $InstallBitmap

  !insertmacro MakeInstallLabel $PrepareLabel 46
  !insertmacro MakeInstallLabel $ExtractLabel 63
  !insertmacro MakeInstallLabel $RegisterLabel 80
  Call UpdateInstallStages
FunctionEnd

Function UpdateInstallStages
  ${If} $PrepareLabel != ""
  ${AndIf} $PrepareLabel != 0
    !insertmacro SetInstallStage $PrepareLabel 1 "$(PrepareStep)"
    !insertmacro SetInstallStage $ExtractLabel 2 "$(ExtractStep)"
    !insertmacro SetInstallStage $RegisterLabel 3 "$(RegisterStep)"
  ${EndIf}
FunctionEnd

Function CloseInstallProgress
  !insertmacro FreeDesignBitmap $InstallArt ${STM_SETIMAGE} $InstallBitmap
FunctionEnd

Function FinishPage
  ${If} $InstallPhase != 4
    Abort
  ${EndIf}
  nsDialogs::Create 1044
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  SetCtlColors $0 "" "EFF9FF"
  GetDlgItem $1 $HWNDPARENT 1
  SendMessage $1 ${WM_SETTEXT} 0 "STR:$(FinishLater)"
  GetDlgItem $1 $HWNDPARENT 3
  ShowWindow $1 ${SW_HIDE}
  GetDlgItem $1 $HWNDPARENT 2
  ShowWindow $1 ${SW_HIDE}

  ${NSD_CreateBitmap} 0u 0u 106u 193u ""
  Pop $FinishArt
  !insertmacro FitDesignBitmap $FinishArt "$PLUGINSDIR\t6-wizard.bmp" ${STM_SETIMAGE} $FinishBitmap

  ${NSD_CreateLabel} 123u 31u 190u 29u "✓  $(FinishTitle)"
  Pop $0
  CreateFont $1 "$(^Font)" 17 700
  SendMessage $0 ${WM_SETFONT} $1 1
  SetCtlColors $0 "153C61" "EFF9FF"

  ${NSD_CreateLabel} 123u 66u 186u 32u "$(FinishText)"
  Pop $0
  SetCtlColors $0 "153C61" "EFF9FF"

  ${If} $LANGUAGE == ${LANG_SIMPCHINESE}
    File /oname=$PLUGINSDIR\t6-launch.bmp "assets/Launch-hans.bmp"
  ${ElseIf} $LANGUAGE == ${LANG_ENGLISH}
    File /oname=$PLUGINSDIR\t6-launch.bmp "assets/Launch-en.bmp"
  ${Else}
    File /oname=$PLUGINSDIR\t6-launch.bmp "assets/Launch-hant.bmp"
  ${EndIf}
  ; Native push button, with a bitmap for its visual label and text for accessibility.
  nsDialogs::CreateControl "Button" 0x50018080 0 123u 111u 184u 33u "$(LaunchText)"
  Pop $LaunchButton
  System::Call 'uxtheme::SetWindowTheme(p "$LaunchButton", w "", w "")'
  !insertmacro FitDesignBitmap $LaunchButton "$PLUGINSDIR\t6-launch.bmp" ${BM_SETIMAGE} $LaunchBitmap
  ${If} $LaunchBitmap == 0
    ${NSD_RemoveStyle} $LaunchButton 0x80
  ${EndIf}
  ${NSD_OnClick} $LaunchButton StartInstalledLauncher
  System::Call 'user32::SetFocus(p "$LaunchButton")'
  nsDialogs::Show
FunctionEnd

Function StartInstalledLauncher
  Pop $0
  ClearErrors
  ExecShell "open" "$INSTDIR\T6Launcher.exe"
  ${If} ${Errors}
    MessageBox MB_ICONEXCLAMATION "$(FinishLaunchError)"
    Return
  ${EndIf}
  System::Call 'user32::PostMessageW(p "$HWNDPARENT", i ${WM_COMMAND}, p 1, p 0)'
FunctionEnd

Function FinishPageLeave
  !insertmacro FreeDesignBitmap $LaunchButton ${BM_SETIMAGE} $LaunchBitmap
  !insertmacro FreeDesignBitmap $FinishArt ${STM_SETIMAGE} $FinishBitmap
FunctionEnd

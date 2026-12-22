; PMS desktop installer additions.
; The shop's data (database, pictures, backups, license) is in %ProgramData%\PMS, never in the
; install folder. Uninstalling asks before deleting it (default: keep), so a reinstall or an
; update never loses anything.
!macro customUnInstall
  ${ifNot} ${isUpdated}
    MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 \
      "Also delete this shop's data (database, pictures, backups and license) from this PC?$\r$\nThis can't be undone. Choose No to keep it.$\r$\n$\r$\nهل تريد حذف بيانات المحل كمان (قاعدة البيانات والصور والنسخ الاحتياطية والترخيص)؟ مش هينفع ترجع. اختر No عشان تحتفظ بيها." \
      IDNO keepData
    ; NSIS has no $COMMONAPPDATA: with the shell context set to all users, $APPDATA is %ProgramData%.
    SetShellVarContext all
    RMDir /r "$APPDATA\PMS"
    keepData:
  ${endIf}
!macroend

; The data folder is shared by every Windows user of the shop's PC: users may change files in it
; (the database, backups), so whoever signs in to Windows can open PMS.
!macro customInstall
  SetShellVarContext all
  CreateDirectory "$APPDATA\PMS"
  nsExec::Exec 'icacls "$APPDATA\PMS" /grant *S-1-5-32-545:(OI)(CI)M /T /C /Q'
!macroend

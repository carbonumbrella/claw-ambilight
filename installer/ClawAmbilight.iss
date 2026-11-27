; Installer for ClawAmbilight (Inno Setup 6). Built by ..\build.cmd (dotnet publish -> ..\publish\fd, then ISCC).
; Per-user install (no admin). If the .NET 10 Desktop Runtime is missing it is downloaded from
; Microsoft and installed (that step alone shows UAC).

#define AppName "ClawAmbilight"
#define AppExe "ClawAmbilight.exe"
#define AppVersion GetVersionNumbersString("..\publish\fd\ClawAmbilight.exe")
#define RuntimeUrl "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe"

[Setup]
AppId={{6C1B7E2A-4F3D-4C8E-9B5A-2E7D1C0A9F31}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={cm:AppTitle} {#AppVersion}
AppPublisher=ClawAmbilight
AppComments={cm:AppComments}
DefaultDirName={localappdata}\Programs\ClawAmbilight
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=..\publish\installer
OutputBaseFilename=ClawAmbilight-Setup-{#AppVersion}
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={cm:AppTitle}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
WizardSizePercent=100
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=no

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
ru.AppTitle=Подсветка Claw
ru.AppComments=Подсветка стиков и ABXY на MSI Claw по картинке на экране
ru.TaskAutostart=Запускать вместе с Windows (в трее)
ru.TaskGroupExtra=Дополнительно:
ru.TaskDesktop=Ярлык на рабочем столе
ru.RunOpen=Открыть настройки подсветки
ru.DlTitle=Загрузка .NET 10
ru.DlDesc=Для работы нужна среда .NET 10 Desktop Runtime от Microsoft.
ru.DlFail=Не удалось скачать .NET 10:
ru.DlManual=Установите .NET 10 Desktop Runtime вручную с dotnet.microsoft.com.
ru.InstallFail=.NET 10 не установился (код
en.AppTitle=ClawAmbilight
en.AppComments=Ambient LED backlighting for MSI Claw sticks and ABXY buttons
en.TaskAutostart=Start with Windows (in tray)
en.TaskGroupExtra=Additional options:
en.TaskDesktop=Create desktop shortcut
en.RunOpen=Open lighting settings
en.DlTitle=Downloading .NET 10
en.DlDesc=.NET 10 Desktop Runtime from Microsoft is required.
en.DlFail=Failed to download .NET 10:
en.DlManual=Install .NET 10 Desktop Runtime manually from dotnet.microsoft.com.
en.InstallFail=.NET 10 installation failed (code

[Tasks]
Name: "autostart"; Description: "{cm:TaskAutostart}"; GroupDescription: "{cm:TaskGroupExtra}"
Name: "desktopicon"; Description: "{cm:TaskDesktop}"; GroupDescription: "{cm:TaskGroupExtra}"

[Files]
Source: "..\publish\fd\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{cm:AppTitle}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{cm:AppTitle}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; autostart is the per-user logon task "ClawAmbilight" (the Run key waits for the desktop in Xbox mode)
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "ClawAmbilight"; \
  Flags: deletevalue uninsdeletevalue

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--set-autostart on"; Tasks: autostart; Flags: runhidden waituntilterminated
Filename: "{app}\{#AppExe}"; Parameters: "--set-autostart off"; Tasks: not autostart; Flags: runhidden waituntilterminated
Filename: "{app}\{#AppExe}"; Description: "{cm:RunOpen}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; graceful exit turns the LEDs off before the files go away
Filename: "{app}\{#AppExe}"; Parameters: "--quit"; RunOnceId: "QuitApp"; Flags: runhidden waituntilterminated
Filename: "{app}\{#AppExe}"; Parameters: "--set-autostart off"; RunOnceId: "Autostart"; Flags: runhidden waituntilterminated

[UninstallDelete]
; settings in %APPDATA%\ClawAmbilight are kept on purpose (a reinstall keeps the user's setup)
Type: dirifempty; Name: "{app}"

[Code]
var
  DownloadPage: TDownloadWizardPage;

function RuntimeInstalled: Boolean;
var
  R: TFindRec;
begin
  Result := FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\10.*'), R);
  if Result then FindClose(R);
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(CustomMessage('DlTitle'), CustomMessage('DlDesc'), nil);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Code: Integer;
begin
  Result := True;
  if (CurPageID = wpReady) and not RuntimeInstalled then
  begin
    DownloadPage.Clear;
    DownloadPage.Add('{#RuntimeUrl}', 'windowsdesktop-runtime-win-x64.exe', '');
    DownloadPage.Show;
    try
      try
        DownloadPage.Download;
      except
        SuppressibleMsgBox(CustomMessage('DlFail') + ' ' + AddPeriod(GetExceptionMessage) + #13#10 +
          CustomMessage('DlManual'), mbError, MB_OK, IDOK);
        Result := False;
        Exit;
      end;
    finally
      DownloadPage.Hide;
    end;
    // ShellExec (not Exec) so the runtime installer can raise its own UAC prompt
    if not ShellExec('', ExpandConstant('{tmp}\windowsdesktop-runtime-win-x64.exe'), '/install /quiet /norestart', '',
                     SW_SHOW, ewWaitUntilTerminated, Code) or not RuntimeInstalled then
    begin
      SuppressibleMsgBox(CustomMessage('InstallFail') + ' ' + IntToStr(Code) + ').', mbError, MB_OK, IDOK);
      Result := False;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  // stop a running copy (any install location) so the exe can be replaced; it turns the LEDs off
  ExtractTemporaryFile('{#AppExe}');
  if RuntimeInstalled then
    Exec(ExpandConstant('{tmp}\{#AppExe}'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(800);
  Result := '';
end;

; Sufler installer (Inno Setup 7). Built by build-installer.ps1, which passes:
;   /DPublishDir=<self-contained publish folder>  /DAppVersion=<version shown to the user>

#ifndef PublishDir
  #error PublishDir must point to the self-contained publish folder
#endif
#define AppExe "Sufler.exe"
#define AppFileVersion GetVersionNumbersString(AddBackslash(PublishDir) + AppExe)
#ifndef AppVersion
  #define AppVersion AppFileVersion
#endif

[Setup]
AppId={{5F6CA1F6-9A14-4AD6-9433-0B8501BE87BF}
AppName=Sufler
AppVersion={#AppVersion}
AppVerName=Sufler {#AppVersion}
AppPublisher=Oleksandr Nikonov
VersionInfoVersion={#AppFileVersion}
VersionInfoProductName=Sufler
VersionInfoDescription=Sufler Setup
; Per-user install into %LOCALAPPDATA%\Programs\Sufler: no administrator rights needed.
PrivilegesRequired=lowest
DefaultDirName={autopf}\Sufler
DisableProgramGroupPage=yes
SetupArchitecture=x64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.14393
WizardStyle=modern dynamic
SetupIconFile=..\Assets\Sufler.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName=Sufler
Compression=lzma2/ultra64
SolidCompression=yes
OutputBaseFilename=Sufler-Setup-{#AppVersion}

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Sufler"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\Sufler"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,Sufler}"; Flags: nowait postinstall skipifsilent

[Code]
const
  // Must match Program.SingleInstanceMutexName and Program.ExitEventName.
  RunningMutex = 'Local\Sufler.SingleInstance';
  ExitEvent = 'Local\Sufler.Exit';
  EVENT_MODIFY_STATE = $0002;
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValue = 'Sufler';
  DataQuestion = 'Also delete the downloaded dictionaries, the grammar checker and the Sufler settings?';

function OpenEvent(DesiredAccess: DWORD; InheritHandle: BOOL; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SetEvent(Event: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

function WaitForExit(TimeoutMs: Integer): Boolean;
var
  Waited: Integer;
begin
  Waited := 0;
  while CheckForMutexes(RunningMutex) and (Waited < TimeoutMs) do
  begin
    Sleep(100);
    Waited := Waited + 100;
  end;
  Result := not CheckForMutexes(RunningMutex);
end;

// Asks a running Sufler to exit through its named event and kills it only if it doesn't respond
// (or is an older build without the event).
function CloseRunningSufler: Boolean;
var
  Event: THandle;
  Exited: Boolean;
  ResultCode: Integer;
begin
  Result := True;
  if not CheckForMutexes(RunningMutex) then
  begin
    Exit;
  end;
  Log('Sufler is running: asking it to exit');
  Exited := False;
  Event := OpenEvent(EVENT_MODIFY_STATE, False, ExitEvent);
  if Event <> 0 then
  begin
    if SetEvent(Event) then
    begin
      Exited := WaitForExit(10000);
    end;
    CloseHandle(Event);
  end;
  if not Exited then
  begin
    Log('Sufler did not exit: terminating it');
    Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    WaitForExit(5000);
  end;
  // The mutex is closed just before the process ends: give it a moment to release its files.
  Sleep(500);
  Result := not CheckForMutexes(RunningMutex);
  if Result then
  begin
    Log('Sufler has exited');
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseRunningSufler then
  begin
    Result := 'Sufler is still running. Exit it from the tray icon menu and run Setup again.';
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
  DataDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseRunningSufler;
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    // The app writes its own autostart entry: remove it only if it points to this installation.
    if RegQueryStringValue(HKCU, RunKey, RunValue, Command) then
    begin
      if Pos(Lowercase(ExpandConstant('{app}\{#AppExe}')), Lowercase(Command)) > 0 then
      begin
        RegDeleteValue(HKCU, RunKey, RunValue);
      end;
    end;
    // Nested ifs: the message box must never be reached in a silent uninstall.
    DataDir := ExpandConstant('{localappdata}\Sufler');
    if DirExists(DataDir) and not UninstallSilent then
    begin
      if MsgBox(DataQuestion + #13#10#13#10 + DataDir, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(DataDir, True, True, True);
      end;
    end;
  end;
end;

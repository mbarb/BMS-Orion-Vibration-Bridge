#define MyAppName "BMS Orion Vibration Bridge"
#define MyAppExeName "BMS-Orion-Vibration.exe"
; The version comes from AssemblyFileVersion in src/OrionBridge.cs (0.6.4.0 becomes 0.6.4).
#define MyAppVersion RemoveFileExt(GetVersionNumbersString("..\bin\" + MyAppExeName))
#define TestAppName "BMS Orion Vibration Bridge ViperAce Test"

[Setup]
; Same AppId and folder as v0.6.1, so existing installations are upgraded in place. Do not change.
AppId={{8EC5075B-CA08-48BF-9914-23FB317D3608}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
; Held by every released version while it runs, the ViperAce Test one included.
AppMutex=Local\BMSOrionVibrationBridge
DefaultDirName={localappdata}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
OutputDir=..\dist
OutputBaseFilename=BMS-Orion-Vibration-Setup-v{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\assets\orion.ico

[Files]
Source: "..\bin\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
; Left by the v0.4 installer, whose uninstall entry is replaced by this one.
Type: files; Name: "{app}\Uninstall.exe"
Type: files; Name: "{group}\Uninstall.lnk"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\BMSOrionVibration"; Flags: deletekey

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: checkedonce

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Monitor Only"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--monitor"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent

[Code]
const
  UninstallRoot = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\';
  TestInnoKey = '{C67F269C-B985-42C0-9A27-0A78308FF9CF}_is1';
  TestNativeKey = 'BMSOrionVibrationViperAceTest';

{ Removes the program, shortcuts and uninstall entry of the separate ViperAce Test
  application. Its settings files stay in the old folder as a backup. }
procedure RemoveTestApplication;
var
  Dir, Uninstaller: String;
  Code: Integer;
begin
  Dir := ExpandConstant('{localappdata}\{#TestAppName}');
  if RegQueryStringValue(HKCU, UninstallRoot + TestInnoKey, 'UninstallString', Uninstaller) then
  begin
    Uninstaller := RemoveQuotes(Uninstaller);
    if FileExists(Uninstaller) then
      Exec(Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
  DeleteFile(Dir + '\{#MyAppExeName}');
  DeleteFile(Dir + '\Uninstall.exe');
  DeleteFile(ExpandConstant('{userdesktop}\{#TestAppName}.lnk'));
  DelTree(ExpandConstant('{userprograms}\{#TestAppName}'), True, True, True);
  RegDeleteKeyIncludingSubkeys(HKCU, UninstallRoot + TestNativeKey);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;
  if not DirExists(ExpandConstant('{localappdata}\{#TestAppName}')) then
    Exit;
  if Exec(ExpandConstant('{app}\{#MyAppExeName}'), '--import-settings', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0) then
    RemoveTestApplication
  else
    SuppressibleMsgBox('The settings of the ViperAce Test version could not be imported, so that version was left installed.', mbError, MB_OK, IDOK);
end;

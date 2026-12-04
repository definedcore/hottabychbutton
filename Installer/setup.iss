#define MyAppName "Hottabych Internet"
#define MyAppVersion "1.0 RC2"
#define MyAppPublisher "Hottabych Internet Project"
#define MyAppExeName "HottabychInternet.exe"

[Setup]
AppId={{B1E87C16-6D9A-4E10-9C4B-31B1D82A5C71}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\HottabychInternet
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=Output
OutputBaseFilename=HottabychInternetSetup
Compression=lzma
SolidCompression=yes
PrivilegesRequired=lowest
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "startup"; Description: "Запускать Хоттабыча при входе в Windows"; GroupDescription: "Дополнительные параметры:"; Flags: unchecked
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительные параметры:"; Flags: unchecked
Name: "wallpapers"; Description: "Установить обои с раковиной"; GroupDescription: "Дополнительные параметры:"; Flags: checkedonce

[Files]
Source: "..\Source\bin\Release\HottabychInternet.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Source\bin\Release\Resources\*"; DestDir: "{app}\Resources"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\Wallpapers\Original\Original.jpg"; DestDir: "{app}\Wallpapers"; Flags: ignoreversion; Tasks: wallpapers

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "HottabychInternet"; ValueData: """{app}\{#MyAppExeName}"""; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить {#MyAppName}"; Flags: postinstall nowait skipifsilent

[Code]
function SystemParametersInfoW(uiAction, uiParam: Integer; pvParam: String; fWinIni: Integer): Integer;
  external 'SystemParametersInfoW@user32.dll stdcall';

procedure CurStepChanged(CurStep: TSetupStep);
var
  WallpaperFile: String;
begin
  if (CurStep = ssPostInstall) and IsTaskSelected('wallpapers') then
  begin
    WallpaperFile := ExpandConstant('{app}\Wallpapers\Original.jpg');
    if FileExists(WallpaperFile) then
      SystemParametersInfoW($0014, 0, WallpaperFile, $0001 or $0002);
  end;
end;



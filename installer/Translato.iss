#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\installer"
#endif

#define AppName "Translato"
#define AppExe "Translato.exe"
#define AppExePath "app\" + AppExe

[Setup]
#ifndef AppIdValue
  #define AppIdValue "{{6F1C7E2A-4B9D-4E8A-9C3F-2D7B1A5E8C40}"
#endif
AppId={#AppIdValue}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=Krint
#ifdef RepoUrl
AppPublisherURL={#RepoUrl}
AppSupportURL={#RepoUrl}/issues
AppUpdatesURL={#RepoUrl}/releases
#endif
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DisableDirPage=no
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
UninstallDisplayIcon={app}\{#AppExePath}
UninstallDisplayName={#AppName}
SetupIconFile=..\src\Translato\Assets\AppIcon.ico
WizardStyle=modern dynamic
WizardSmallImageFile=..\src\Translato\Assets\AppIcon.png
WizardSmallImageFileDynamicDark=..\src\Translato\Assets\AppIcon.png
WizardSizePercent=110
ShowLanguageDialog=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
Compression=lzma2/ultra64
SolidCompression=yes
OutputDir={#OutputDir}
OutputBaseFilename={#AppName}-{#AppVersion}-Setup
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"; LicenseFile: "terms.en.txt"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"; LicenseFile: "terms.ru.txt"
Name: "uk"; MessagesFile: "compiler:Languages\Ukrainian.isl"; LicenseFile: "terms.uk.txt"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"; LicenseFile: "terms.en.txt"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"; LicenseFile: "terms.en.txt"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"; LicenseFile: "terms.en.txt"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"; LicenseFile: "terms.en.txt"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"; LicenseFile: "terms.en.txt"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"; LicenseFile: "terms.en.txt"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"; LicenseFile: "terms.en.txt"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"; LicenseFile: "terms.en.txt"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"; LicenseFile: "terms.en.txt"

[CustomMessages]
en.AutoStart=Start Translato when Windows starts
ru.AutoStart=Запускать Translato вместе с Windows
uk.AutoStart=Запускати Translato разом із Windows
de.AutoStart=Translato mit Windows starten
fr.AutoStart=Lancer Translato au démarrage de Windows
es.AutoStart=Iniciar Translato con Windows
it.AutoStart=Avvia Translato all’avvio di Windows
pl.AutoStart=Uruchamiaj Translato razem z systemem Windows
ptbr.AutoStart=Iniciar o Translato com o Windows
tr.AutoStart=Translato’yu Windows ile birlikte başlat
ja.AutoStart=Windows の起動時に Translato を開始する
ko.AutoStart=Windows 시작 시 Translato 실행
en.StartupGroup=Startup:
ru.StartupGroup=Запуск:
uk.StartupGroup=Запуск:
de.StartupGroup=Start:
fr.StartupGroup=Démarrage :
es.StartupGroup=Inicio:
it.StartupGroup=Avvio:
pl.StartupGroup=Uruchamianie:
ptbr.StartupGroup=Inicialização:
tr.StartupGroup=Başlangıç:
ja.StartupGroup=起動:
ko.StartupGroup=시작:

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "autostart"; Description: "{cm:AutoStart}"; GroupDescription: "{cm:StartupGroup}"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[InstallDelete]
Type: filesandordirs; Name: "{app}\app"; Check: IsOurAppDir

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExePath}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExePath}"; Tasks: desktopicon; Check: not IsUpdate or HasDesktopIcon
Name: "{app}\{#AppName}"; Filename: "{app}\{#AppExePath}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#AppName}"; \
    ValueData: """{app}\{#AppExePath}"" --tray"; Tasks: autostart; Flags: uninsdeletevalue; Check: not IsUpdate
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "{#AppName}"; ValueType: none; \
    Tasks: not autostart; Flags: deletevalue uninsdeletevalue; Check: not IsUpdate

[Run]
Filename: "{app}\{#AppExePath}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExePath}"; Flags: nowait runasoriginaluser; Check: IsUpdate and not IsTray
Filename: "{app}\{#AppExePath}"; Parameters: "--tray"; Flags: nowait runasoriginaluser; Check: IsUpdate and IsTray

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Translato.Update"

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/IM {#AppExe} /F"; Flags: runhidden; RunOnceId: "KillTranslato"

[CustomMessages]
CloseApp=Translato is running. Close it (right-click the tray icon → Exit) and click Retry.
ru.CloseApp=Translato сейчас запущен. Закройте его (правой кнопкой по значку в трее → «Выход») и нажмите «Повтор».
uk.CloseApp=Translato зараз запущено. Закрийте його (правою кнопкою на значку в треї → «Вихід») і натисніть «Повторити».

[Code]
const
  AppMutexName = 'Local\Translato.SingleInstance';

function IsUpdate: Boolean;
begin
  Result := WizardSilent and (Pos('/UPDATE', UpperCase(GetCmdTail)) > 0);
end;

function HasDesktopIcon: Boolean;
begin
  Result := FileExists(ExpandConstant('{autodesktop}\{#AppName}.lnk'));
end;

function IsOurAppDir: Boolean;
begin
  Result := FileExists(ExpandConstant('{app}\app\Translato.exe'));
end;

function IsTray: Boolean;
begin
  Result := Pos('/TRAY', UpperCase(GetCmdTail)) > 0;
end;

procedure RemoveOldLayout;
var
  Dir: String;
  FindRec: TFindRec;
begin
  Dir := ExpandConstant('{app}');
  if not (FileExists(Dir + '\Translato.exe') and DirExists(Dir + '\Microsoft.UI.Xaml')) then Exit;
  if FindFirst(Dir + '\*', FindRec) then
  try
    repeat
      if (FindRec.Name = '.') or (FindRec.Name = '..') then Continue;
      if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
      begin
        if (FindRec.Name = 'Assets') or (FindRec.Name = 'Strings') or (FindRec.Name = 'Microsoft.UI.Xaml') or
           FileExists(Dir + '\' + FindRec.Name + '\Microsoft.ui.xaml.dll.mui') then
          DelTree(Dir + '\' + FindRec.Name, True, True, True);
      end
      else if (CompareText(ExtractFileExt(FindRec.Name), '.dll') = 0) or (CompareText(ExtractFileExt(FindRec.Name), '.winmd') = 0) or
              (CompareText(ExtractFileExt(FindRec.Name), '.pri') = 0) or (CompareText(ExtractFileExt(FindRec.Name), '.json') = 0) or
              (CompareText(ExtractFileExt(FindRec.Name), '.pdb') = 0) or (CompareText(FindRec.Name, 'Translato.exe') = 0) or
              (CompareText(FindRec.Name, 'createdump.exe') = 0) or (CompareText(FindRec.Name, 'RestartAgent.exe') = 0) then
        DeleteFile(Dir + '\' + FindRec.Name);
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

var
  InstallDone: Boolean;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then RemoveOldLayout;
  if CurStep = ssPostInstall then InstallDone := True;
end;

procedure DeinitializeSetup;
var
  Exe, Params: String;
  Code: Integer;
begin
  if not IsUpdate or InstallDone then Exit;
  Exe := ExpandConstant('{param:APPEXE|}');
  if (Exe = '') or not FileExists(Exe) then Exit;
  Params := '';
  if IsTray then Params := '--tray';
  ExecAsOriginalUser(Exe, Params, '', SW_SHOWNORMAL, ewNoWait, Code);
end;

function InitializeSetup: Boolean;
var
  Tries: Integer;
begin
  Result := True;
  Tries := 0;
  while CheckForMutexes(AppMutexName) do
  begin
    if WizardSilent then
    begin
      if Tries >= 120 then
      begin
        Result := False;
        Exit;
      end;
      Sleep(250);
      Tries := Tries + 1;
    end
    else if MsgBox(CustomMessage('CloseApp'), mbError, MB_RETRYCANCEL) = IDCANCEL then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

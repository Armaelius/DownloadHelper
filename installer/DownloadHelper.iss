#define MyAppName "Download Helper"
#define MyAppVersion "1.7.10"
#define MyAppPublisher "Суровов О.А. aka Armael"
#define MyAppExeName "DownloadHelper.exe"

[Setup]
AppId={{2A454927-928B-42AA-9884-47F48643045E}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL=https://armael.ru/
AppSupportURL=https://armael.ru/
AppCopyright=© 2026 Суровов О.А. aka Armael — https://armael.ru/
DefaultDirName={localappdata}\Programs\DownloadHelper
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.18363
OutputDir=..\release
OutputBaseFilename=DownloadHelper-Setup-{#MyAppVersion}
SetupIconFile=..\app\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=no
CloseApplications=yes
RestartApplications=no
RestartIfNeededByRun=no
VersionInfoVersion=1.7.10.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoCopyright=© 2026 Суровов О.А. aka Armael — https://armael.ru/
VersionInfoDescription={#MyAppName} — установка
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
russian.FinishedLabel=Программа [name] установлена. Ярлык Download Helper находится в меню «Пуск». Приложение не прописывается в автозапуск.
russian.ConfirmUninstall=Удалить Download Helper? Настройки и журналы в папке %LOCALAPPDATA%\DownloadHelper останутся на диске.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык Download Helper на рабочем столе"; GroupDescription: "Дополнительно:"; Flags: unchecked

[Files]
Source: "..\release\DownloadHelper\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Comment: "Скачивание видео и фото с сайтов"
Name: "{autoprograms}\{#MyAppName}\Удалить {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon; Comment: "Скачивание видео и фото с сайтов"

[Registry]
Root: "HKCU"; Subkey: "Software\Google\Chrome\NativeMessagingHosts\com.armael.downloadhelper"; ValueType: string; ValueData: "{localappdata}\DownloadHelper\native-host\com.armael.downloadhelper.json"; Flags: uninsdeletekey
Root: "HKCU"; Subkey: "Software\Microsoft\Edge\NativeMessagingHosts\com.armael.downloadhelper"; ValueType: string; ValueData: "{localappdata}\DownloadHelper\native-host\com.armael.downloadhelper.json"; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--register-native-host"; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "Запустить Download Helper"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#MyAppExeName}"; Flags: nowait; Check: IsAutoUpdate

[Code]
function IsAutoUpdate(): Boolean;
begin
  Result := ExpandConstant('{param:AUTOUPDATE|0}') = '1';
end;

function IsDotNet48Installed(): Boolean;
var
  Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full',
    'Release', Release) and (Release >= 528040);
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if not IsDotNet48Installed() then
  begin
    MsgBox('Для работы Download Helper нужен .NET Framework 4.8 или новее.' + #13#10 +
           'В Windows 11 он уже входит в систему; на более старой Windows установите обновления.',
           mbCriticalError, MB_OK);
    Result := False;
  end;
end;

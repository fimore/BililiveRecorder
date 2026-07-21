#ifndef MyAppVersion
  #define MyAppVersion "2.18.1.1"
#endif

[Setup]
AppId={{53D6BAB0-8E67-414A-821D-A95B9DF93348}
AppName=BililiveRecorder WinUI 3
AppVersion={#MyAppVersion}
AppVerName=BililiveRecorder WinUI 3 {#MyAppVersion}
AppPublisher=fimore
AppPublisherURL=https://github.com/fimore/BililiveRecorder
AppSupportURL=https://github.com/fimore/BililiveRecorder/issues
AppUpdatesURL=https://github.com/fimore/BililiveRecorder/releases
DefaultDirName={localappdata}\Programs\BililiveRecorder WinUI 3
DefaultGroupName=BililiveRecorder WinUI 3
DisableProgramGroupPage=yes
UninstallDisplayName=BililiveRecorder WinUI 3 {#MyAppVersion}
UninstallDisplayIcon={app}\BililiveRecorder.WinUI.exe
LicenseFile=LICENSE
InfoBeforeFile=installer\ATTRIBUTION.txt
SetupIconFile=BililiveRecorder.WPF\installer.ico
OutputDir=artifacts\installer
OutputBaseFilename=BililiveRecorder-WinUI3-{#MyAppVersion}-win-x64-setup
SourceDir=..
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
PrivilegesRequired=lowest
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
CloseApplicationsFilter=BililiveRecorder.WinUI.exe
RestartApplications=no
SetupLogging=yes
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany=fimore
VersionInfoDescription=Unofficial native WinUI 3 refactor of BililiveRecorder
VersionInfoProductName=BililiveRecorder WinUI 3
VersionInfoProductVersion={#MyAppVersion}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加快捷方式："; Flags: unchecked

[Files]
Source: "artifacts\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\BililiveRecorder WinUI 3"; Filename: "{app}\BililiveRecorder.WinUI.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\BililiveRecorder WinUI 3"; Filename: "{app}\BililiveRecorder.WinUI.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\BililiveRecorder.WinUI.exe"; Description: "启动 BililiveRecorder WinUI 3"; Flags: nowait postinstall skipifsilent

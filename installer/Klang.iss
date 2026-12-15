; Klang Windows installer (Inno Setup 6)
; Build the payload first:  powershell -File scripts/build-release.ps1
; Compile:                  ISCC.exe /DAppVersion=0.1.3 installer\Klang.iss

#ifndef AppVersion
  #define AppVersion "0.1.3"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\release\Klang"
#endif

[Setup]
AppId={{B7A0E2C4-5D1F-4B8A-9C3E-2F6D8A1B4C70}
AppName=Klang
AppVersion={#AppVersion}
AppVerName=Klang {#AppVersion}
AppPublisher=SilasNet
AppPublisherURL=https://klang.silasnet.win
AppSupportURL=https://github.com/silasnetwin/Klang-WPF
AppUpdatesURL=https://github.com/silasnetwin/Klang-WPF/releases
AppCopyright=Copyright (c) 2026 Silas / Klang. All rights reserved.
DefaultDirName={localappdata}\Programs\Klang
DefaultGroupName=Klang
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=Klang-Setup
SetupIconFile=..\resources\klang.ico
UninstallDisplayIcon={app}\Klang.App.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=..\LICENSE
InfoBeforeFile=..\THIRD-PARTY-NOTICES.md

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "Desktop-Verknüpfung erstellen"; GroupDescription: "Zusätzliche Verknüpfungen:"
Name: "autostart"; Description: "Klang beim Anmelden starten"; GroupDescription: "Startoptionen:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Klang"; Filename: "{app}\Klang.App.exe"
Name: "{group}\Klang deinstallieren"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Klang"; Filename: "{app}\Klang.App.exe"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Klang"; ValueData: """{app}\Klang.App.exe"" --minimized"; Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\Klang.App.exe"; Description: "Klang starten"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

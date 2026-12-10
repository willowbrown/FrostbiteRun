; Inno Setup script for the Windows installer (FrostbiteRun-Setup.exe).
; Build:  iscc /DAppVersion=1.1.0 /DSourceDir=..\publish\FrostbiteRun installer\FrostbiteRun.iss
; The release workflow does this automatically. SourceDir is the folder made by `dotnet publish -r win-x64 --self-contained`.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\FrostbiteRun"
#endif

[Setup]
AppId={{6D1C2E5B-8F3A-4C71-9B52-0E7A4F9D3C18}
AppName=Frostbite Run
AppVersion={#AppVersion}
AppVerName=Frostbite Run {#AppVersion}
AppPublisher=WilBrown Creative
AppPublisherURL=https://wilbrown.net/frostbiterun/
AppSupportURL=https://github.com/willowbrown/FrostbiteRun/issues
AppUpdatesURL=https://github.com/willowbrown/FrostbiteRun/releases
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\Frostbite Run
DefaultGroupName=Frostbite Run
DisableProgramGroupPage=yes
; installs for just you without asking for admin rights; the dialog lets people choose "all users" instead
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\publish
OutputBaseFilename=FrostbiteRun-Setup
SetupIconFile=..\FrostbiteRun\FrostbiteRun.ico
UninstallDisplayIcon={app}\FrostbiteRun.exe
UninstallDisplayName=Frostbite Run
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: recursesubdirs createallsubdirs ignoreversion

[Icons]
Name: "{autoprograms}\Frostbite Run"; Filename: "{app}\FrostbiteRun.exe"; IconFilename: "{app}\FrostbiteRun.exe"
Name: "{autodesktop}\Frostbite Run"; Filename: "{app}\FrostbiteRun.exe"; IconFilename: "{app}\FrostbiteRun.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\FrostbiteRun.exe"; Description: "Start Frostbite Run"; Flags: nowait postinstall skipifsilent

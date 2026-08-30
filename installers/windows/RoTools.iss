; ---------------------------------------------------------------------------
;  RoTools installer (Inno Setup 6)
;
;  Compile:
;    iscc /DVersion=2.0.0-beta.1 /DSourceExe=..\..\dist\RoTools-2.0.0-beta.1-win-x64.exe installers\windows\RoTools.iss
;
;  Installs per-user into %LOCALAPPDATA%\Programs\RoTools, so it never prompts
;  for admin rights - which is also what lets the in-app updater run it silently.
; ---------------------------------------------------------------------------

#ifndef Version
  #define Version "0.0.0-dev"
#endif
#ifndef SourceExe
  #define SourceExe "..\..\dist\RoTools-" + Version + "-win-x64.exe"
#endif

; Inno needs a plain numeric version for the file metadata.
#define NumericVersion Copy(Version, 1, Pos("-", Version + "-") - 1)

[Setup]
AppId={{07121FF2-62EF-4AFA-B2CF-9C6262A756E3}
AppName=RoTools
AppVersion={#Version}
AppVerName=RoTools {#Version}
AppPublisher=RoTools
AppSupportURL=https://github.com/nickstar14/RoTools
AppUpdatesURL=https://github.com/nickstar14/RoTools/releases
VersionInfoVersion={#NumericVersion}
VersionInfoProductVersion={#NumericVersion}

DefaultDirName={autopf}\RoTools
DefaultGroupName=RoTools
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

OutputDir=..\..\dist
OutputBaseFilename=RoTools-{#Version}-win-x64-setup
SetupIconFile=..\..\assets\icon.ico
UninstallDisplayIcon={app}\RoTools.exe
UninstallDisplayName=RoTools {#Version}

Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; Let Restart Manager close a running RoTools during an in-app update, and
; bring it back afterwards.
CloseApplications=yes
RestartApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; DestName: "RoTools.exe"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\RoTools"; Filename: "{app}\RoTools.exe"
Name: "{autodesktop}\RoTools"; Filename: "{app}\RoTools.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RoTools.exe"; Description: "Launch RoTools"; Flags: nowait postinstall skipifsilent

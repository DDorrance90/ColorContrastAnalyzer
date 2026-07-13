; Inno Setup script for Color Contrast Analyzer.
; Built by the release workflow with:  iscc /DAppVersion=X.Y.Z installer\setup.iss
; Expects the published app in ..\publish (dotnet publish output).

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

#define AppName "Color Contrast Analyzer"
#define AppExe "ColorContrastAnalyzer.exe"
; TODO: replace OWNER/REPO with your GitHub path
#define AppURL "https://github.com/OWNER/REPO"

[Setup]
; Keep this GUID stable across releases so upgrades replace the old install.
AppId={{C7A9D2E4-5B31-4F8E-9C06-2D7B54A1F3B9}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Color Contrast Analyzer contributors
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}/issues
DefaultDirName={autopf}\{#AppName}
DisableProgramGroupPage=yes
; Per-user install: no admin/UAC prompt; {autopf} resolves to %LOCALAPPDATA%\Programs.
PrivilegesRequired=lowest
LicenseFile=..\LICENSE
OutputDir=Output
OutputBaseFilename=ColorContrastAnalyzer-{#AppVersion}-setup
SetupIconFile=..\ColorContrastAnalyzer\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#StringChange(AppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

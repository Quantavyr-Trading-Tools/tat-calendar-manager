#ifndef AppExe
  #error AppExe must point to the compiled application
#endif
#ifndef AppIcon
  #error AppIcon must point to the generated application icon
#endif
#ifndef OutputDir
  #define OutputDir "..\dist\desktop"
#endif
#ifndef AppVersion
  #error AppVersion must match the application assembly version
#endif

[Setup]
; Keep this installation identity across versions for in-place upgrades.
AppId={{B094EFA7-E15C-48A6-8985-C343B752CF07}
AppName=TAT Calendar Manager
AppVersion={#AppVersion}
AppPublisher=mablass
DefaultDirName={localappdata}\Programs\TAT Calendar Manager
DefaultGroupName=TAT Calendar Manager
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=TAT-Calendar-Manager-Setup-{#AppVersion}
SetupIconFile={#AppIcon}
UninstallDisplayIcon={app}\TAT-Calendar-Manager.exe
ArchitecturesInstallIn64BitMode=x64os
ArchitecturesAllowed=x64os
MinVersion=10.0
VersionInfoVersion={#AppVersion}.0
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
DisableProgramGroupPage=yes
AllowNoIcons=yes
Uninstallable=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\TAT Calendar Manager"; Filename: "{app}\TAT-Calendar-Manager.exe"; IconFilename: "{app}\TAT-Calendar-Manager.exe"
Name: "{autodesktop}\TAT Calendar Manager"; Filename: "{app}\TAT-Calendar-Manager.exe"; IconFilename: "{app}\TAT-Calendar-Manager.exe"; Tasks: desktopicon

[Code]
function InitializeSetup(): Boolean;
begin
  Result := IsDotNetInstalled(net48, 0) and FileExists(ExpandConstant('{sys}\winsqlite3.dll'));
  if not Result then
    SuppressibleMsgBox('This program requires .NET Framework 4.8 and the Windows winsqlite3.dll component.',
      mbError, MB_OK, IDOK);
end;

; Inno Setup script for Voce. Build with:  iscc /DAppVersion=1.1.0 /DSourceDir=..\publish\Voce Voce.iss
;
; - Installs per user (no admin prompt) into %LOCALAPPDATA%\Programs\Voce, so the Data folder next to
;   Voce.exe stays writable.
; - Upgrading installs over the same folder (same AppId). Data\ and Invoices\ are never shipped, replaced
;   or removed, so the existing database is kept; Voce upgrades it to the latest format on first start,
;   after saving a backup in Data\backups.
; - A fresh install can adopt the database from a portable copy of Voce.
; - Uninstalling leaves Data\ and Invoices\ in place.

#ifndef AppVersion
  #define AppVersion "1.1.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish\Voce"
#endif

[Setup]
AppId={{6F1B3C2E-8A4D-4E7B-9C35-2D7A1E9B4F60}
AppName=Voce
AppVersion={#AppVersion}
AppVerName=Voce {#AppVersion}
AppPublisher=Voce
DefaultDirName={localappdata}\Programs\Voce
DisableDirPage=auto
DisableProgramGroupPage=yes
DefaultGroupName=Voce
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\publish
OutputBaseFilename=VoceSetup-{#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\Voce.exe
UninstallDisplayName=Voce
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "\Data\*,\Invoices\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Voce"; Filename: "{app}\Voce.exe"
Name: "{autodesktop}\Voce"; Filename: "{app}\Voce.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Voce.exe"; Description: "Start Voce"; Flags: nowait postinstall skipifsilent

[Code]
var
  ImportPage: TInputFileWizardPage;

function ExistingDatabase: String;
begin
  Result := ExpandConstant('{app}\Data\voce.db');
end;

procedure InitializeWizard;
begin
  ImportPage := CreateInputFilePage(wpSelectDir,
    'Bring across existing data',
    'Have you been using the portable (zip) version of Voce?',
    'If so, choose the voce.db file in its Data folder to copy your details, employers and invoices into this installation. ' +
    'The portable copy is left untouched. Leave this blank to start with sample data.');
  ImportPage.Add('Existing database (optional):', 'Voce database (voce.db)|voce.db|Database files (*.db)|*.db|All files|*.*', '.db');
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  // Upgrades already have their own database: nothing to import.
  Result := (PageID = ImportPage.ID) and FileExists(ExistingDatabase);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Src: String;
begin
  Result := True;
  if CurPageID = ImportPage.ID then
  begin
    Src := Trim(ImportPage.Values[0]);
    if (Src <> '') and not FileExists(Src) then
    begin
      MsgBox('That file does not exist: ' + Src, mbError, MB_OK);
      Result := False;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Src, Dest: String;
begin
  if CurStep = ssPostInstall then
  begin
    Src := Trim(ImportPage.Values[0]);
    Dest := ExistingDatabase;
    if (Src <> '') and FileExists(Src) and not FileExists(Dest) then
    begin
      ForceDirectories(ExtractFileDir(Dest));
      if not FileCopy(Src, Dest, True) then
        MsgBox('Could not copy the database from ' + Src + '. You can copy it to ' + Dest + ' yourself.', mbError, MB_OK);
    end;
  end;
end;

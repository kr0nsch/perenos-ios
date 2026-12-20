; Isolated smoke test, no app installation, registry entries or uninstall registration.
[Setup]
AppName=Perenos storage checks
AppVersion=1
CreateAppDir=no
Uninstallable=no
PrivilegesRequired=lowest
OutputBaseFilename=StorageChecks
DisableWelcomePage=yes
DisableFinishedPage=yes
CloseApplications=no
RestartApplications=no

[CustomMessages]
MigrationFailed=Fixture migration failed

[Code]
#include "Migration.inc"
#include "DataCleanup.inc"

procedure Check(const Condition: Boolean; const Description: String);
begin
  if not Condition then
    RaiseException(Description);
end;

procedure Sample(const Path: String);
begin
  Check(ForceDirectories(ExtractFileDir(Path)), 'Could not create fixture');
  Check(SaveStringToFile(Path, 'sample', False), 'Could not write fixture');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Current, Previous: String;
begin
  if CurStep <> ssInstall then
    Exit;
  Current := ExpandConstant('{tmp}\fixture\Perenos');
  Previous := ExpandConstant('{tmp}\fixture\AppBridge');
  Sample(Previous + '\saved.ipa');
  MovePreviousInstallationDirectory(Previous, Current);
  Check(FileExists(Current + '\saved.ipa'), 'Previous installation was not migrated');
  Sample(Previous + '\other.ipa');
  MovePreviousInstallationDirectory(Previous, Current);
  Check(FileExists(Previous + '\other.ipa'), 'Existing folders were merged');
  Sample(Current + '\settings.json');
  Sample(Current + '\Logs\Perenos-today.log');
  Sample(Current + '\Logs\my-notes.txt');
  Sample(Current + '\Icons\icon.png');
  Sample(Current + '\PairRecords\device.plist');
  Sample(Current + '\ipatool\keychain.key');
  Sample(Current + '\ipatool\.ipatool\cookies');
  Sample(Current + '\accounts\someone\.ipatool\account');
  Sample(Current + '\accounts\someone\backup.ipa');
  Sample(Current + '\Downloads\saved.ipa');
  Sample(Current + '\Downloads\.perenos-downloads\pending.ipa.tmp');
  RemoveManagedData(Current);
  Check(not FileExists(Current + '\settings.json'), 'Settings were left behind');
  Check(not FileExists(Current + '\Logs\Perenos-today.log'), 'Log was left behind');
  Check(not DirExists(Current + '\Icons'), 'Icon cache was left behind');
  Check(not DirExists(Current + '\PairRecords'), 'Pair record was left behind');
  Check(not DirExists(Current + '\ipatool'), 'Primary session was left behind');
  Check(not FileExists(Current + '\accounts\someone\.ipatool\account'), 'Secondary session was left behind');
  Check(FileExists(Current + '\Logs\my-notes.txt'), 'User file in log directory was deleted');
  Check(FileExists(Current + '\saved.ipa'), 'IPA in data root was deleted');
  Check(FileExists(Current + '\accounts\someone\backup.ipa'), 'IPA in account directory was deleted');
  Check(FileExists(Current + '\Downloads\saved.ipa'), 'Library contents were deleted');
  Check(FileExists(Current + '\Downloads\.perenos-downloads\pending.ipa.tmp'), 'Partial download was deleted');
  Log('Perenos storage checks passed');
end;

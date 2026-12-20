// A custom IPA library can live anywhere, including inside the data directory.
// Delete only application-owned files. Do not follow junctions or symbolic links.
function PerenosFileAttributes(const Path: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';

function IsRegularDirectory(const Path: String): Boolean;
var
  Attr: LongWord;
begin
  Attr := PerenosFileAttributes(Path);
  Result := ((Attr and $10) <> 0) and ((Attr and $400) = 0);
end;

procedure RemoveEmptyFolder(const Folder: String);
begin
  if IsRegularDirectory(Folder) then
    RemoveDir(Folder);
end;

procedure RemoveMatchingFiles(const Folder, Mask: String);
var
  Item: TFindRec;
begin
  if not IsRegularDirectory(Folder) then
    Exit;
  if FindFirst(AddBackslash(Folder) + Mask, Item) then
  try
    repeat
      if (Item.Attributes and $410) = 0 then
        DeleteFile(AddBackslash(Folder) + Item.Name);
    until not FindNext(Item);
  finally
    FindClose(Item);
  end;
end;

procedure RemoveAccountFiles(const Home: String);
var
  State: String;
begin
  if not IsRegularDirectory(Home) then
    Exit;
  State := AddBackslash(Home) + '.ipatool';
  RemoveMatchingFiles(Home, 'keychain.key');
  RemoveMatchingFiles(State, 'account');
  RemoveMatchingFiles(State, 'cookies');
  RemoveEmptyFolder(State);
  RemoveEmptyFolder(Home);
end;

procedure RemoveManagedData(const Root: String);
var
  Accounts, Folder: String;
  Item: TFindRec;
begin
  if not IsRegularDirectory(Root) then
    Exit;
  RemoveMatchingFiles(Root, 'settings.json');
  RemoveMatchingFiles(Root, 'settings.json.tmp');
  RemoveMatchingFiles(Root, 'russian-app-catalog.json');
  Folder := AddBackslash(Root) + 'Logs';
  RemoveMatchingFiles(Folder, 'Perenos-*.log');
  RemoveMatchingFiles(Folder, 'AppBridge-*.log');
  RemoveEmptyFolder(Folder);
  Folder := AddBackslash(Root) + 'Icons';
  RemoveMatchingFiles(Folder, '*.png');
  RemoveEmptyFolder(Folder);
  Folder := AddBackslash(Root) + 'PairRecords';
  RemoveMatchingFiles(Folder, '*.plist');
  RemoveMatchingFiles(Folder, '*.pem');
  RemoveEmptyFolder(Folder);
  RemoveAccountFiles(AddBackslash(Root) + 'ipatool');
  Accounts := AddBackslash(Root) + 'accounts';
  if IsRegularDirectory(Accounts) then
  begin
    if FindFirst(AddBackslash(Accounts) + '*', Item) then
    try
      repeat
        if (Item.Name <> '.') and (Item.Name <> '..') and ((Item.Attributes and $410) = $10) then
          RemoveAccountFiles(AddBackslash(Accounts) + Item.Name);
      until not FindNext(Item);
    finally
      FindClose(Item);
    end;
    RemoveDir(Accounts);
  end;
  RemoveDir(Root);
end;

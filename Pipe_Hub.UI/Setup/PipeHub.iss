#ifndef AppDir
  #define AppDir Work + "\app"
#endif

[Setup]
AppId={{56E691A8-BD5C-4FC0-973C-5B4996BC257D}
AppName=Pipe Hub Demo
AppVersion=1.0.0
AppPublisher=Pipe Hub
VersionInfoDescription=Pipe Hub Demo
DefaultDirName={localappdata}\Programs\Pipe Hub Demo
DefaultGroupName=Pipe Hub Demo
UninstallDisplayIcon={app}\Pipe_Hub.UI.exe
PrivilegesRequired=lowest
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
MinVersion=10.0.19041
DisableDirPage=no
DisableProgramGroupPage=yes
DisableWelcomePage=no
AllowUNCPath=no
AllowNetworkDrive=no
WizardStyle=modern dark polar
WizardSizePercent=113
#ifdef Online
OutputBaseFilename=PipeHub_Setup_Online
Compression=lzma2/ultra64
#else
OutputBaseFilename=PipeHub_Setup
Compression=lzma2/fast
#endif
SolidCompression=yes
SetupLogging=yes
LicenseFile={#Work}\localdb.rtf
RestartApplications=no
CloseApplicationsFilter=Pipe_Hub.UI.exe
#include "Vietnamese.iss"

[Tasks]
Name: "desktop"; Description: "Tạo biểu tượng Pipe Hub trên màn hình nền"; Flags: checkedonce

[Files]
#ifdef Online
Source: "{#Work}\cache\MicrosoftEdgeWebview2Setup.exe"; Flags: dontcopy nocompression
#else
Source: "{#Work}\cache\vc_redist.x64.exe"; Flags: dontcopy nocompression
Source: "{#Work}\cache\SqlLocalDB.msi"; Flags: dontcopy nocompression
Source: "{#Work}\cache\MicrosoftEdgeWebView2RuntimeInstallerX64.exe"; Flags: dontcopy nocompression
#endif
Source: "{#AppDir}\*"; DestDir: "{app}"; Excludes: "*.pdb,*.mdf,*.ldf,*.WebView2\*,*.log,appsettings.*.json"; Flags: ignoreversion recursesubdirs sortfilesbyextension

[Icons]
Name: "{userprograms}\Pipe Hub Demo"; Filename: "{app}\Pipe_Hub.UI.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Pipe Hub Demo"; Filename: "{app}\Pipe_Hub.UI.exe"; WorkingDir: "{app}"; Tasks: desktop

[Run]
Filename: "{app}\Pipe_Hub.UI.exe"; WorkingDir: "{app}"; Description: "Mở Pipe Hub Demo"; Flags: nowait postinstall skipifsilent; Check: CanLaunch

[Code]
const
  SqlKey = 'SOFTWARE\Microsoft\Microsoft SQL Server Local DB\Installed Versions';
  EdgeKey = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  VCKey = 'SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64';
var
  Progress: TOutputProgressWizardPage;
#ifdef Online
  Downloads: TDownloadWizardPage;
#endif
  RebootRequired: Boolean;

function HasLocalDB: Boolean;
var
  Keys: TArrayOfString;
  I: Integer;
  Path: String;
begin
  Result := False;
  if not RegGetSubkeyNames(HKLM64, SqlKey, Keys) then exit;
  for I := 0 to GetArrayLength(Keys) - 1 do
    if (StrToIntDef(Copy(Keys[I], 1, Pos('.', Keys[I])-1), 0) >= 15)
      and RegQueryStringValue(HKLM64, SqlKey + '\' + Keys[I], 'InstanceAPIPath', Path)
      and FileExists(Path) and FileExists(ExtractFilePath(Path) + 'sqlservr.exe') then
    begin
      Result := True;
      exit;
    end;
end;

function HasEdgeAt(Root: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Root, EdgeKey, 'pv', Version) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

function HasWebView: Boolean;
begin
  Result := HasEdgeAt(HKLM32) or HasEdgeAt(HKCU32);
end;

function HasVCAt(Root: Integer): Boolean;
var
  Installed: Cardinal;
  Version: String;
  Packed: Int64;
begin
  Result := RegQueryDWordValue(Root, VCKey, 'Installed', Installed) and (Installed = 1)
    and RegQueryStringValue(Root, VCKey, 'Version', Version);
  if not Result then exit;
  if Copy(Version, 1, 1) = 'v' then Delete(Version, 1, 1);
  Result := StrToVersion(Version, Packed) and
    (ComparePackedVersion(Packed, PackVersionComponents(14,51,36247,0)) >= 0);
end;

function HasVC: Boolean;
begin
  Result := HasVCAt(HKLM64) or HasVCAt(HKLM32);
end;

function CanLaunch: Boolean;
begin
  Result := not RebootRequired;
end;

function NeedRestart: Boolean;
begin
  Result := RebootRequired;
end;

procedure InitializeWizard;
begin
  Progress := CreateOutputProgressPage('Đang chuẩn bị Pipe Hub', 'Kiểm tra các thành phần của Microsoft');
#ifdef Online
  Downloads := CreateDownloadPage('Đang tải thành phần còn thiếu',
    'Giữ kết nối Internet trong khi tải và kiểm tra tệp từ Microsoft.', nil);
#endif
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpLicense) and HasLocalDB;
end;

function ComponentLine(Name: String; Found: Boolean): String;
begin
  if Found then Result := '    ' + Name + '  ·  Đã có'
#ifdef Online
  else Result := '    ' + Name + '  ·  Sẽ tải và cài đặt';
#else
  else Result := '    ' + Name + '  ·  Sẽ cài đặt';
#endif
end;

function UpdateReadyMemo(Space, NL, UserInfo, Dir, SetupType, Components, GroupName, Tasks: String): String;
begin
  Result := Dir + NL + NL + 'Thành phần Microsoft' + NL +
    ComponentLine('Visual C++ x64', HasVC) + NL +
    ComponentLine('SQL Server Express LocalDB', HasLocalDB) + NL +
    ComponentLine('Microsoft Edge WebView2', HasWebView) + NL + NL +
    'Dữ liệu mẫu lưu riêng trong PipeHubDemoDb khi mở lần đầu.';
  if Tasks <> '' then Result := Result + NL + NL + Tasks;
end;

#ifdef Online
function DownloadMissingComponents: String;
begin
  Result := '';
  if HasVC and HasLocalDB then exit;
  Downloads.Clear;
  if not HasVC then
    Downloads.Add('{#VcUrl}', 'vc_redist.x64.exe', '{#VcHash}');
  if not HasLocalDB then
    Downloads.Add('{#SqlUrl}', 'SqlLocalDB.msi', '{#SqlHash}');
  Downloads.Show;
  try
    try
      Downloads.Download;
    except
      if Downloads.AbortedByUser then
        Result := 'Đã hủy tải. Chọn thử lại để tiếp tục.'
      else
        Result := 'Không thể tải hoặc xác minh tệp Microsoft. Kiểm tra kết nối rồi thử lại, hoặc dùng bộ cài ngoại tuyến.' + #13#10 +
          GetExceptionMessage;
    end;
  finally
    Downloads.Hide;
  end;
end;
#endif

function InstallDependency(Name, FileName, Params: String; Step: Integer): String;
var
  Code: Integer;
  Started, Ready: Boolean;
  Path: String;
begin
  Result := '';
  Progress.SetText('Đang cài ' + Name, 'Nếu Windows yêu cầu quyền quản trị, hãy kiểm tra nhà phát hành Microsoft.');
  Progress.SetProgress(Step-1, 3);
  Path := ExpandConstant('{tmp}\') + FileName;
#ifdef Online
  if Step = 3 then
  begin
    Progress.SetText('Đang tải và cài WebView2', 'Giữ kết nối Internet cho đến khi Microsoft hoàn tất cài đặt.');
    ExtractTemporaryFile(FileName);
  end
  else if (not FileExists(Path)) or
    ((Step = 1) and (CompareText(GetSHA256OfFile(Path), '{#VcHash}') <> 0)) or
    ((Step = 2) and (CompareText(GetSHA256OfFile(Path), '{#SqlHash}') <> 0)) then
  begin
    Result := 'Không thể xác minh ' + Name + '. Hãy mở lại bộ cài hoặc dùng bản ngoại tuyến.';
    exit;
  end;
#else
  ExtractTemporaryFile(FileName);
#endif
  if Step = 2 then
  begin
    Params := '/i "' + Path + '" ' + Params;
    Path := ExpandConstant('{sys}\msiexec.exe');
  end;
  if Step = 3 then
    Started := Exec(Path, Params, ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, Code)
  else
    Started := ShellExec('runas', Path, Params, ExpandConstant('{sys}'), SW_SHOWNORMAL, ewWaitUntilTerminated, Code);
  Log(Format('%s result %d', [Name, Code]));
  if not Started then
  begin
    Result := 'Không mở được bộ cài ' + Name + '. ' + SysErrorMessage(Code);
    exit;
  end;
  if (Code = 3010) or (Code = 1641) then RebootRequired := True;
  case Step of
    1: Ready := HasVC;
    2: Ready := HasLocalDB;
    3: Ready := HasWebView;
  end;
  if not Ready then
  begin
    Result := 'Chưa cài được ' + Name + ' (mã ' + IntToStr(Code) + '). Hãy kiểm tra quyền cài đặt và dung lượng trống rồi thử lại.';
#ifdef Online
    if Step = 3 then Result := Result + ' WebView2 cần kết nối Internet. Bạn cũng có thể dùng bản ngoại tuyến.';
#endif
  end;
  Progress.SetProgress(Step, 3);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  Log(Format('Before setup: VC=%d LocalDB=%d WebView2=%d', [Ord(HasVC), Ord(HasLocalDB), Ord(HasWebView)]));
  if HasVC and HasLocalDB and HasWebView then exit;
  if WizardSilent then
  begin
    Result := 'Hãy mở bộ cài ở chế độ tương tác để cài các thành phần Microsoft còn thiếu.';
    exit;
  end;
  if not HasLocalDB and not WizardForm.LicenseAcceptedRadio.Checked then
  begin
    Result := 'Hãy xem và chấp nhận điều khoản LocalDB trước khi tiếp tục.';
    exit;
  end;
#ifdef Online
  Result := DownloadMissingComponents;
  if Result <> '' then exit;
#endif
  Progress.Show;
  try
    if not HasVC then
      Result := InstallDependency('Visual C++ x64', 'vc_redist.x64.exe', '/install /passive /norestart', 1);
    if (Result = '') and not HasLocalDB then
      Result := InstallDependency('SQL Server Express LocalDB', 'SqlLocalDB.msi',
        '/passive /norestart IACCEPTSQLLOCALDBLICENSETERMS=YES', 2);
    if (Result = '') and not HasWebView then
#ifdef Online
      Result := InstallDependency('WebView2', 'MicrosoftEdgeWebview2Setup.exe', '/silent /install', 3);
#else
      Result := InstallDependency('WebView2', 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe', '/silent /install', 3);
#endif
    if Result <> '' then NeedsRestart := RebootRequired;
  finally
    Progress.Hide;
  end;
end;

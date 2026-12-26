; Per-user installer in the look of the iMesh 12 one. Compiled by build.ps1:
;   ISCC /DAppVersion=1.1.0 installer\imesh.iss
; The file must stay UTF-8 with a BOM, or the Hebrew text breaks.

#ifndef AppVersion
  #error Pass /DAppVersion=x.y.z
#endif
#define Exe "iMesh-Retro.exe"
#define Repo "https://github.com/dor2500/imesh-retro"

[Setup]
; Never change AppId: Windows uses it to recognise an existing installation.
AppId={{6C0B4C5E-6B0E-4E0B-9E57-2F6A1D3C8B12}
AppName=iMesh Retro
AppVersion={#AppVersion}
AppVerName=iMesh Retro {#AppVersion}
AppPublisher=dor2500
AppPublisherURL={#Repo}
AppSupportURL={#Repo}/issues
AppUpdatesURL={#Repo}/releases
VersionInfoVersion={#AppVersion}
VersionInfoDescription=iMesh Retro Setup
DefaultDirName={localappdata}\Programs\iMesh Retro
DisableWelcomePage=yes
DisableDirPage=auto
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
; Inherited by the copy started on the last page, where it would block music folders behind symbolic links.
RedirectionGuard=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=no
UsePreviousTasks=no
OutputDir=..\dist
OutputBaseFilename=iMesh-Retro-Setup
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName=iMesh Retro
WizardStyle=classic
WizardSizePercent=100
ShowLanguageDialog=yes
; The program file is already compressed.
Compression=lzma2/fast
SolidCompression=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "he"; MessagesFile: "compiler:Languages\Hebrew.isl"

[Messages]
en.SetupWindowTitle=iMesh Installation
he.SetupWindowTitle=התקנת iMesh
en.FinishedHeadingLabel=iMesh is ready!
he.FinishedHeadingLabel=התוכנה iMesh מוכנה!
en.FinishedLabel=The installation is complete. Songs, people and downloads are waiting inside.
he.FinishedLabel=ההתקנה הסתיימה. השירים, האנשים וההורדות מחכים בפנים.
en.FinishedLabelNoIcons=The installation is complete. Songs, people and downloads are waiting inside.
he.FinishedLabelNoIcons=ההתקנה הסתיימה. השירים, האנשים וההורדות מחכים בפנים.
he.SelectTasksLabel2=בחרו מה להוסיף, ואז לחצו על "הבא".
en.ClickFinish=
he.ClickFinish=

[CustomMessages]
; Hebrew lines are broken by hand: some Windows versions cut Hebrew words in the middle.
en.Hello=Welcome to iMesh!
he.Hello=ברוכים הבאים ל-iMesh!
en.Intro=Listen to music from a huge catalog, enjoy DJ stations and share your library with friends on your network.
he.Intro=האזינו למוזיקה מקטלוג ענק, תיהנו מתחנות DJ%nושתפו את הספרייה עם חברים ברשת שלכם.
en.Agree=By clicking "Next" you agree to the <a id="TERMS.md">Terms of Use</a> and <a id="PRIVACY.md">Privacy Policy</a>.
he.Agree=בלחיצה על "הבא" אתם מסכימים ל<a id="TERMS.md">תנאי השימוש</a> ול<a id="PRIVACY.md">מדיניות הפרטיות</a>.
en.NoExtras=No toolbars and no extra programs are installed.
he.NoExtras=לא מותקנים סרגלים או תוכנות נוספות.
en.Credit=Unofficial fan project by dor2500
he.Credit=פרויקט מעריצים לא רשמי מאת dor2500
en.Desktop=Create a desktop shortcut
he.Desktop=קיצור דרך בשולחן העבודה
en.Startup=Run iMesh when Windows starts
he.Startup=הפעלת iMesh עם Windows
en.Launch=Start iMesh now
he.Launch=הפעלת iMesh עכשיו
en.StillOpen=iMesh is still open from another file. Right-click its icon next to the clock, choose Exit, and then press Retry.
he.StillOpen=התוכנה iMesh עדיין פתוחה מקובץ אחר.%nלחצו לחיצה ימנית על הסמל שלה ליד השעון,%nבחרו "יציאה", ואז לחצו על "נסה שנית".
en.WebView=Playing songs from the catalog needs the Microsoft WebView2 component, which is missing on this computer. Open its download page?
he.WebView=כדי לנגן שירים מהקטלוג חסר במחשב הרכיב WebView2 של Microsoft.%nלפתוח את דף ההורדה שלו?
en.DeleteData=Also delete your settings, playlists and search history?%n%nMusic you downloaded is kept either way.
he.DeleteData=למחוק גם את ההגדרות, רשימות ההשמעה והיסטוריית החיפוש?%n%nהמוזיקה שהורדתם נשארת בכל מקרה.

[Tasks]
Name: "desktop"; Description: "{cm:Desktop}"
Name: "startup"; Description: "{cm:Startup}"; Flags: unchecked

[Files]
Source: "..\dist\{#Exe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "banner\*.bmp"; Flags: dontcopy

[Icons]
Name: "{userprograms}\iMesh Retro"; Filename: "{app}\{#Exe}"

[Run]
Filename: "{app}\{#Exe}"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[Registry]
; Written by the program itself (Preferences, Run iMesh when Windows starts).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "iMesh Retro"; Flags: uninsdeletevalue

[UninstallDelete]
Type: files; Name: "{userdesktop}\iMesh.lnk"

[Code]
const
  WebViewKey = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  WebViewPage = 'https://developer.microsoft.com/microsoft-edge/webview2/';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

var
  Hello: TWizardPage;
  Updating, TasksReady: Boolean;

function GetWindowLong(Wnd: HWND; Index: Integer): Longint;
external 'GetWindowLongW@user32.dll stdcall';
function SetWindowLong(Wnd: HWND; Index: Integer; Value: Longint): Longint;
external 'SetWindowLongW@user32.dll stdcall';

procedure OpenLink(Sender: TObject; const Link: string; LinkType: TSysLinkType);
var
  Code: Integer;
begin
  ShellExec('open', '{#Repo}/blob/main/' + Link, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

function BannerFile: String;
var
  Scale: Integer;
begin
  Scale := 200;
  if ScaleX(100) <= 175 then Scale := 175;
  if ScaleX(100) <= 150 then Scale := 150;
  if ScaleX(100) <= 125 then Scale := 125;
  if ScaleX(100) <= 100 then Scale := 100;
  Result := ActiveLanguage + IntToStr(Scale) + '.bmp';
end;

procedure AddBanner(Owner: TWinControl);
var
  Image: TBitmapImage;
  Line: TBevel;
begin
  Image := TBitmapImage.Create(WizardForm);
  Image.Parent := Owner;
  Image.SetBounds(0, 0, WizardForm.ClientWidth, ScaleY(57));
  Image.Stretch := True;
  Image.Bitmap.LoadFromFile(ExpandConstant('{tmp}\') + BannerFile);
  Line := TBevel.Create(WizardForm);
  Line.Parent := Owner;
  Line.Shape := bsTopLine;
  Line.SetBounds(0, ScaleY(57), WizardForm.ClientWidth, ScaleY(2));
end;

procedure Heading(Text: TNewStaticText);
begin
  Text.AutoSize := False;
  Text.SetBounds(ScaleX(14), ScaleY(71), WizardForm.ClientWidth - ScaleX(28), ScaleY(24));
  Text.Font.Name := 'Arial';
  Text.Font.Size := 12;
  Text.Font.Style := [fsBold];
  Text.Font.Color := clWindowText;
  Text.Color := clBtnFace;
end;

{ Cancel on one side and Next on the other, as in the original. }
procedure PlaceButtons;
var
  Top, Edge: Integer;
begin
  Top := WizardForm.ClientHeight - ScaleY(38);
  Edge := WizardForm.ClientWidth - ScaleX(14);
  WizardForm.CancelButton.SetBounds(ScaleX(14), Top, ScaleX(78), ScaleY(23));
  WizardForm.NextButton.SetBounds(Edge - ScaleX(138), Top, ScaleX(138), ScaleY(23));
  WizardForm.BackButton.SetBounds(Edge - ScaleX(224), Top, ScaleX(78), ScaleY(23));
  if WizardForm.RightToLeft then begin
    WizardForm.CancelButton.Left := Edge - ScaleX(78);
    WizardForm.NextButton.Left := ScaleX(14);
    WizardForm.BackButton.Left := ScaleX(160);
  end;
end;

procedure InitializeWizard;
var
  Intro, NoExtras, Credit: TNewStaticText;
  Agree: TNewLinkLabel;
  Wide, Foot: Integer;
begin
  ExtractTemporaryFile(BannerFile);
  Updating := WizardForm.PrevAppDir <> '';
  Wide := WizardForm.ClientWidth;
  Foot := WizardForm.ClientHeight - ScaleY(52);

  WizardForm.OuterNotebook.SetBounds(0, 0, Wide, Foot);
  WizardForm.Bevel.SetBounds(ScaleX(14), Foot, Wide - ScaleX(28), ScaleY(2));
  WizardForm.MainPanel.Visible := False;
  WizardForm.Bevel1.Visible := False;
  AddBanner(WizardForm.InnerPage);
  WizardForm.PageNameLabel.Parent := WizardForm.InnerPage;
  Heading(WizardForm.PageNameLabel);
  WizardForm.InnerNotebook.SetBounds(ScaleX(14), ScaleY(100), Wide - ScaleX(28), Foot - ScaleY(106));

  AddBanner(WizardForm.FinishedPage);
  WizardForm.FinishedPage.Color := clBtnFace;
  WizardForm.WizardBitmapImage2.Visible := False;
  Heading(WizardForm.FinishedHeadingLabel);

  Credit := TNewStaticText.Create(WizardForm);
  Credit.Parent := WizardForm;
  Credit.AutoSize := False;
  Credit.Font.Size := 7;
  Credit.Font.Color := clGrayText;
  Credit.Caption := CustomMessage('Credit');
  Credit.SetBounds(ScaleX(14), WizardForm.ClientHeight - ScaleY(14), Wide - ScaleX(28), ScaleY(13));
  PlaceButtons;

  Hello := CreateCustomPage(wpWelcome, CustomMessage('Hello'), '');
  Intro := TNewStaticText.Create(Hello);
  Intro.Parent := Hello.Surface;
  Intro.AutoSize := False;
  Intro.WordWrap := True;
  Intro.Caption := CustomMessage('Intro');
  Intro.Font.Size := 10;
  Intro.SetBounds(0, 0, Hello.SurfaceWidth - ScaleX(60), ScaleY(60));
  Agree := TNewLinkLabel.Create(Hello);
  Agree.Parent := Hello.Surface;
  Agree.Caption := CustomMessage('Agree');
  Agree.OnLinkClick := @OpenLink;
  NoExtras := TNewStaticText.Create(Hello);
  NoExtras.Parent := Hello.Surface;
  NoExtras.Caption := CustomMessage('NoExtras');
  NoExtras.Top := Hello.SurfaceHeight - NoExtras.Height - ScaleY(6);
  Agree.Top := NoExtras.Top - ScaleY(19);
  { The link control lays its parts from left to right unless the window itself is mirrored. }
  if WizardForm.RightToLeft then
    SetWindowLong(Agree.Handle, -20, GetWindowLong(Agree.Handle, -20) or $400000);
end;

{ The shortcuts can also be changed inside the program, so an update shows what is there now. }
procedure ReadTasks;
begin
  if TasksReady or (ExpandConstant('{param:TASKS|}') <> '') then
    Exit;
  TasksReady := True;
  if Updating then begin
    if FileExists(ExpandConstant('{userdesktop}\iMesh.lnk')) then
      WizardSelectTasks('desktop')
    else
      WizardSelectTasks('!desktop');
  end;
  if RegValueExists(HKCU, RunKey, 'iMesh Retro') then
    WizardSelectTasks('startup');
end;

procedure CurPageChanged(CurPageID: Integer);
var
  Wide: Integer;
begin
  if CurPageID = wpSelectTasks then
    ReadTasks;
  if CurPageID = wpFinished then begin
    Wide := WizardForm.ClientWidth;
    WizardForm.FinishedLabel.SetBounds(ScaleX(14), ScaleY(102), Wide - ScaleX(28), ScaleY(40));
    WizardForm.RunList.SetBounds(ScaleX(14), ScaleY(150), Wide - ScaleX(28), ScaleY(60));
  end;
  PlaceButtons;
end;

{ Asks a running copy to save and close. False when it stays open. }
function CloseApp(Path: String): Boolean;
var
  Code: Integer;
begin
  Result := not FileExists(Path) or not Exec(Path, '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code = 0);
end;

function CloseAppOrAsk(Path: String): Boolean;
begin
  Result := CloseApp(Path);
  while not Result do begin
    if SuppressibleMsgBox(CustomMessage('StillOpen'), mbError, MB_RETRYCANCEL, IDCANCEL) <> IDRETRY then
      Exit;
    Result := CloseApp(Path);
  end;
end;

function IsFree(Path: String): Boolean;
begin
  Result := True;
  if FileExists(Path) then
    try
      TFileStream.Create(Path, fmOpenReadWrite or fmShareExclusive).Free;
    except
      Result := False;
    end;
end;

procedure WaitUntilFree(Path: String);
var
  Tries: Integer;
begin
  for Tries := 1 to 50 do begin
    if IsFree(Path) then
      Break;
    Sleep(100);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Path: String;
begin
  Result := '';
  Path := ExpandConstant('{app}\{#Exe}');
  if CloseApp(Path) then
    WaitUntilFree(Path);
end;

function HasWebView: Boolean;
var
  Version: String;
begin
  Result :=
    (RegQueryStringValue(HKLM32, 'SOFTWARE\' + WebViewKey, 'pv', Version) or
     RegQueryStringValue(HKCU, 'Software\' + WebViewKey, 'pv', Version)) and
    (Version <> '') and (Version <> '0.0.0.0');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Choices: String;
  Code: Integer;
begin
  if CurStep <> ssPostInstall then
    Exit;
  { A copy that was downloaded without the installer keeps its settings in memory, so it has to close first. }
  CloseAppOrAsk(ExpandConstant('{app}\{#Exe}'));
  Choices := ActiveLanguage;
  if WizardIsTaskSelected('desktop') then
    Choices := Choices + ',desktop';
  if WizardIsTaskSelected('startup') then
    Choices := Choices + ',startup';
  Exec(ExpandConstant('{app}\{#Exe}'), '--setup ' + Choices, '', SW_HIDE, ewWaitUntilTerminated, Code);
  if not HasWebView then
    if SuppressibleMsgBox(CustomMessage('WebView'), mbConfirmation, MB_YESNO, IDNO) = IDYES then
      ShellExec('open', WebViewPage, '', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

function InitializeUninstall: Boolean;
var
  Path: String;
begin
  Path := ExpandConstant('{app}\{#Exe}');
  { Another copy that is open does not matter here, only this file. }
  Result := CloseApp(Path) or IsFree(Path) or CloseAppOrAsk(Path);
  if Result then
    WaitUntilFree(Path);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Data: String;
begin
  Data := ExpandConstant('{userappdata}\iMeshRetro');
  if (CurUninstallStep = usPostUninstall) and DirExists(Data) then
    if SuppressibleMsgBox(CustomMessage('DeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2, IDNO) = IDYES then
      DelTree(Data, True, True, True);
end;

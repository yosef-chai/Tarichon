; סקריפט Inno Setup להתקנת "תאריכון" ו"הגדרות תאריכון".
; לפני קימפול: dotnet publish ל-App-Files\ ול-SettingsRecovery-Files\ (ראו Guide-Installer.md).

; --- הגדרות בסיסיות של התוכנה - לעדכן לפי הצורך ---
#define MyAppName "תאריכון"
#define MyAppNameEn "Tarichon"
#ifndef MyAppVersion
  #define MyAppVersion "1.1.1"
#endif
#define MyAppPublisher "ישראל אמיתי ו-א.מ."
#define MyAppURL "https://github.com/yosef-chai/Tarichon"
#define MyAppExeName "HebrewTaskbarWidget.exe"
#define MySettingsExeName "HebrewTaskbarWidgetSettings.exe"
#define MySettingsDisplayName "הגדרות תאריכון"

; לעולם לא לשנות: לפיו ההתקנה מזהה שדרוג ולא תוכנה חדשה.
#define MyAppId "{A6E2C9F3-8B7D-4E5A-9C1F-2D4B6A8E0F3C}"

; חייב להיות זהה לשם שב-Services/StartupService.cs.
#define StartupRunValueName "HebrewTaskbarWidget"
#define StartupArgument "--autostart"

; ברירת מחדל לתיקיות הפרסום; build-installer.ps1 מעביר נתיבים משלו דרך /D.
#ifndef MainFilesDir
  #define MainFilesDir "App-Files"
#endif
#ifndef SettingsFilesDir
  #define SettingsFilesDir "SettingsRecovery-Files"
#endif


; =============================================================================

[Setup]
AppId={{#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={localappdata}\Programs\{#MyAppNameEn}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; --- רישוי (ראו License\License-he.txt - כולל גם קרדיט לרכיבי צד שלישי) ---
LicenseFile=License\License-he.txt
; --- הרשאות: התקנה עבור המשתמש הנוכחי בלבד, ללא צורך בהרשאות מנהל
;     ובלי לשאול (התקנה ל-{localappdata}\Programs, לא ל-Program Files) ---
PrivilegesRequired=lowest
; --- ארכיטקטורה: 64-סיביות בלבד, תואם ל-win-x64 שפורסם ---
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; --- קובץ הפלט הסופי ---
OutputDir=Output
OutputBaseFilename=Tarichon-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; --- אייקונים: ראו הסבר מלא במדריך (Guide-Installer.md) על ההבדל בין השניים ---
SetupIconFile=Icons\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardSmallImageFile=Icons\WizardSmall.png
; --- מטא-דאטה כללי ---
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=תוכנית התקנה עבור {#MyAppName}
ShowLanguageDialog=no
UninstallDisplayName={#MyAppName}
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "hebrew"; MessagesFile: "Languages\Hebrew.isl"

[Tasks]
; מסונכרן עם הגדרת ההפעלה האוטומטית בתוכנה (ראו [Code]).
Name: "launchatstartup"; Description: "{cm:LaunchAtStartupTaskDescription}"; GroupDescription: "אפשרויות הפעלה:"
; --- קיצורי דרך על שולחן העבודה - אופציונליים, לשני היישומים בנפרד ---
Name: "desktopicon_main"; Description: "יצירת קיצור דרך ל{#MyAppName} על שולחן העבודה"; GroupDescription: "קיצורי דרך נוספים:"
Name: "desktopicon_settings"; Description: "יצירת קיצור דרך ל{#MySettingsDisplayName} על שולחן העבודה"; GroupDescription: "קיצורי דרך נוספים:"

[Files]
; --- כל קבצי הפרסום (publish) של התוכנה הראשית, כולל תיקיית ההתראות הקוליות ---
Source: "{#MainFilesDir}\*"; Excludes: "*.pdb"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

; --- כלי ההגדרות העצמאי: קובץ exe טבעי יחיד שמפעיל את HebrewTaskbarWidget.exe --settings ---
Source: "{#SettingsFilesDir}\HebrewTaskbarWidgetSettings.exe"; DestDir: "{app}"; Flags: ignoreversion


[Icons]
; --- תפריט התחל: תמיד נוצרים (לא אופציונליים) ---
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\{#MySettingsDisplayName}"; Filename: "{app}\{#MySettingsExeName}"; IconFilename: "{app}\{#MySettingsExeName}"
Name: "{group}\הסרת התקנה"; Filename: "{uninstallexe}"

; --- שולחן העבודה: אופציונלי, לפי הסימון בעמוד "פעולות נוספות" ---
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon_main
Name: "{autodesktop}\{#MySettingsDisplayName}"; Filename: "{app}\{#MySettingsExeName}"; IconFilename: "{app}\{#MySettingsExeName}"; Tasks: desktopicon_settings

[Registry]
; HKA: HKLM בהתקנה לכל המשתמשים, HKCU למשתמש הנוכחי בלבד.
Root: HKA; Subkey: "Software\{#MyAppNameEn}"; ValueType: string; ValueName: "InstallPath"; ValueData: "{app}"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\{#MyAppNameEn}"; ValueType: string; ValueName: "Version"; ValueData: "{#MyAppVersion}"
Root: HKA; Subkey: "Software\{#MyAppNameEn}"; ValueType: string; ValueName: "DisplayName"; ValueData: "{#MyAppName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "הפעלת {#MyAppName} כעת"; Flags: nowait postinstall skipifsilent

[InstallDelete]
; קבצי הריצה של גרסת ה-WPF לא מתאימים לגרסה הזו. VoiceAnnouncements לא נמחקת.
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
Type: files; Name: "{app}\*.pri"
Type: files; Name: "{app}\*.winmd"
Type: filesandordirs; Name: "{app}\runtimes"

[UninstallDelete]
; מנקה קבצי הגדרות/יומן שהתוכנה עצמה יוצרת בזמן ריצה (לא רק את קבצי ההתקנה)
Type: filesandordirs; Name: "{userappdata}\HebrewTaskbarWidget"

; =============================================================================
[Code]

// כותב או מוחק את אותו ערך Run ש-StartupService כותב, באותו פורמט בדיוק.
procedure ApplyStartupTaskToRegistry();
var
  RunKeyPath: string;
  ExeCommand: string;
begin
  RunKeyPath := 'Software\Microsoft\Windows\CurrentVersion\Run';

  if WizardIsTaskSelected('launchatstartup') then
  begin
    ExeCommand := '"' + ExpandConstant('{app}\{#MyAppExeName}') + '" {#StartupArgument}';
    RegWriteStringValue(HKCU, RunKeyPath, '{#StartupRunValueName}', ExeCommand);
  end
  else
  begin
    // מוחקים גם בהתקנה חוזרת, כשהמשתמש ביטל סימון שהיה מסומן.
    if RegValueExists(HKCU, RunKeyPath, '{#StartupRunValueName}') then
      RegDeleteValue(HKCU, RunKeyPath, '{#StartupRunValueName}');
  end;
end;

// יוצר settings.json עם StartWithWindows רק בהתקנה ראשונה; קובץ קיים לא נוגעים בו.
procedure SyncStartupSettingToSettingsFile();
var
  SettingsDir: string;
  SettingsFile: string;
  Content: string;
  BoolText: string;
begin
  SettingsDir := ExpandConstant('{userappdata}\HebrewTaskbarWidget');
  SettingsFile := SettingsDir + '\settings.json';

  if FileExists(SettingsFile) then
  begin
    Exit;
  end;

  if WizardIsTaskSelected('launchatstartup') then
    BoolText := 'true'
  else
    BoolText := 'false';

  Content := '{' + #13#10 + '  "StartWithWindows": ' + BoolText + #13#10 + '}' + #13#10;

  if not DirExists(SettingsDir) then
  begin
    ForceDirectories(SettingsDir);
  end;

  SaveStringToFile(SettingsFile, Content, False);
end;

// אחרי העתקת הקבצים, כדי שנתיב ה-EXE ברישום יהיה תקין.
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    ApplyStartupTaskToRegistry();
    SyncStartupSettingToSettingsFile();
  end;
end;

// סוגרת את הוידג'ט ואת כלי ההגדרות כדי שהקבצים לא יהיו נעולים בהסרה.
// אם התהליך לא רץ, taskkill נכשל וזה בסדר.
procedure TerminateRunningAppProcesses();
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM "{#MyAppExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM "{#MySettingsExeName}"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  // רגע קצר, כדי לתת ל-Windows לשחרר בפועל את הנעילה על הקבצים לפני
  // שממשיכים לשלב שמנסה למחוק אותם.
  Sleep(300);
end;

// מחזירה את המתג של השעון ב-Windows 11, כמו RestoreNative בתוכנה. חל מיד, בלי הפעלה מחדש של Explorer.
procedure RestoreWindows11Clock();
var
  AdvancedKeyPath: string;
  Original, Current: Cardinal;
  TimeFormat: string;
begin
  AdvancedKeyPath := 'Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced';

  // רק אם התוכנה הסתירה. אם השעון כבר גלוי, המשתמש הדליק אותו בעצמו. 2 = הערך לא היה קיים.
  if RegQueryDWordValue(HKCU, 'Software\Tarichon', 'OriginalShowSystrayDateTime', Original) then
  begin
    if RegQueryDWordValue(HKCU, AdvancedKeyPath, 'ShowSystrayDateTimeValueName', Current) and (Current = 0) then
    begin
      if Original = 2 then
        RegDeleteValue(HKCU, AdvancedKeyPath, 'ShowSystrayDateTimeValueName')
      else
        RegWriteDWordValue(HKCU, AdvancedKeyPath, 'ShowSystrayDateTimeValueName', Original);
    end;
    RegDeleteValue(HKCU, 'Software\Tarichon', 'OriginalShowSystrayDateTime');
  end;
  RegDeleteValue(HKCU, 'Software\Tarichon', 'PolicyClearedExplorerStart');

  // שחזור תבנית השעה והשניות, אם התוכנה הרחיבה את השעון
  if RegQueryStringValue(HKCU, 'Software\Tarichon', 'OriginalTimeFormat', TimeFormat) then
  begin
    RegWriteStringValue(HKCU, 'Control Panel\International', 'sTimeFormat', TimeFormat);
    if RegQueryDWordValue(HKCU, 'Software\Tarichon', 'OriginalShowSeconds', Original) then
    begin
      if Original = 2 then
        RegDeleteValue(HKCU, AdvancedKeyPath, 'ShowSecondsInSystemClock')
      else
        RegWriteDWordValue(HKCU, AdvancedKeyPath, 'ShowSecondsInSystemClock', Original);
    end;
    RegDeleteValue(HKCU, 'Software\Tarichon', 'OriginalTimeFormat');
    RegDeleteValue(HKCU, 'Software\Tarichon', 'OriginalShowSeconds');
  end;

  RegDeleteKeyIfEmpty(HKCU, 'Software\Tarichon');
end;

// מנקה את HideClock ואת ערך ההפעלה האוטומטית ומפעילה מחדש את Explorer,
// כמו ApplyFullEffectWithRestart(false) בתוכנה, כדי שגם הרווח יחזור.
procedure RestoreWindowsTaskbarToDefaults();
var
  PolicyKeyPath: string;
  ResultCode: Integer;
begin
  PolicyKeyPath := 'Software\Microsoft\Windows\CurrentVersion\Policies\Explorer';

  // PolicyClearedExplorerStart: התוכנה כבר מחקה את HideClock, אבל ייתכן ש-Explorer הנוכחי עוד מסתיר לפיו
  if RegValueExists(HKCU, PolicyKeyPath, 'HideClock') or
     RegValueExists(HKCU, 'Software\Tarichon', 'PolicyClearedExplorerStart') then
  begin
    RegDeleteValue(HKCU, PolicyKeyPath, 'HideClock');

    // כמו RestartExplorer בתוכנה: רק הפעלה מחדש מחזירה גם את הרווח, לא רק את הנראות.
    Exec('taskkill.exe', '/F /IM explorer.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Sleep(400);
    Exec('explorer.exe', '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    // לפני ש-Inno Setup מוחק את הקבצים, כדי שלא יהיו נעולים.
    TerminateRunningAppProcesses();

    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#StartupRunValueName}');
    // קודם המדיניות: היא קוראת את הסימון ש-RestoreWindows11Clock מוחקת
    RestoreWindowsTaskbarToDefaults();
    RestoreWindows11Clock();
  end;
end;

<p align="center">
  <img src="src/HebrewTaskbarWidget.SettingsRecovery/Assets/app_128.png" alt="" width="96">
</p>

<h1 align="center">תאריכון</h1>

<p align="center">התאריך העברי, פרשת השבוע וזמני היום בשורת המשימות של Windows</p>

<p align="center">
  <a href="https://github.com/yosef-chai/Tarichon/releases/latest"><img src="https://img.shields.io/github/v/release/yosef-chai/Tarichon?label=release" alt="הגרסה האחרונה"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 ו-11">
</p>

<p align="center">
  <a href="https://github.com/yosef-chai/Tarichon/releases/latest"><b>הורדה</b></a> ·
  <a href="#תכונות">תכונות</a> ·
  <a href="CHANGELOG.md">מה חדש</a> ·
  <a href="#בנייה-מקוד-המקור">בנייה</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/popup-dark.png">
    <img src="docs/images/popup-light.png" alt="לוח הזמנים: זמני היום ולוח שנה עברי ולועזי" width="280" align="top">
  </picture>
  &nbsp;&nbsp;
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/settings-dark.png">
    <img src="docs/images/settings-light.png" alt="חלון ההגדרות" width="520" align="top">
  </picture>
</p>

## תכונות

- **וידג'ט בשורת המשימות:** יום, פרשה ותאריך עברי, ולפי בחירה גם מועדים, שעה ותאריך לועזי. יכול להחליף את השעון של Windows.
- **לוח זמנים:** זמני היום ולוח שנה עברי ולועזי, בלחיצה על הוידג'ט.
- **שתי שיטות חישוב:** לוח אור החיים ולוח עתים לבינה, עם עריכה לכל זמן בנפרד.
- **מועדים ופרשות:** לפי לוח ארץ ישראל או חו"ל ולפי מנהג אשכנז או עדות המזרח.
- **התראות:** הודעה צפה, צליל או הקראה קולית לפני כל זמן שבוחרים.
- **תצוגה על שולחן העבודה:** פרטי היום בגדול, בלי להפריע ללחיצות העכבר.
- **עיצוב Windows 11:** מצב בהיר, כהה וניגודיות גבוהה, מימין לשמאל.

## התקנה

מורידים מ[דף הגרסה האחרונה](https://github.com/yosef-chai/Tarichon/releases/latest) אחד משניים:

- **קובץ התקנה:** `Tarichon-Setup-x.y.z.exe`, מתאים לרוב המשתמשים.
- **גרסה ניידת:** `Tarichon-Portable.zip`. מחלצים ומפעילים את `HebrewTaskbarWidget.exe`.

נדרש Windows 10 (גרסה 1809 ומעלה) או Windows 11, בגרסת x64. אין צורך להתקין שום דבר נוסף. התוכנה בודקת עדכונים פעם ביום, ואפשר לכבות את הבדיקה בהגדרות.

## שימוש

- **לחיצה שמאלית** על הוידג'ט פותחת את לוח הזמנים.
- **לחיצה ימנית** פותחת תפריט עם ההגדרות.
- **גרירה עם Ctrl** מזיזה את הוידג'ט.

הוידג'ט לא נראה? `HebrewTaskbarWidgetSettings.exe` פותח את ההגדרות ישירות, ושם אפשר לאפס את המיקום.

## מגבלות

- הזמנים **אינם פסיקת הלכה**. להלכה למעשה יש להתייעץ עם רב.
- הוידג'ט מוצג בשורת המשימות הראשית בלבד.
- הנץ והשקיעה הנראים (מאחורי הרים) אינם מחושבים.
- ייתכן הפרש של עד דקה מהלוחות המודפסים.

לרשימה המלאה ולהסבר על שיטות החישוב: [איך תאריכון עובד](docs/איך-זה-עובד.md).

## בנייה מקוד המקור

נדרש [‎.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). לקובץ ההתקנה נדרשים גם Visual Studio עם רכיבי C++‎ ו-Inno Setup 6.

הרצה:

```powershell
dotnet run --project src\HebrewTaskbarWidget.SettingsRecovery\HebrewTaskbarWidget.csproj -p:Platform=x64
```

בדיקות:

```powershell
dotnet test tests\HebrewTaskbarWidget.Tests
```

קובץ התקנה וגרסה ניידת:

```powershell
installer\build-installer.bat
```

פרטים נוספים ב[מדריך ההתקנה](installer/Guide-Installer.md).

## תודות ורישיון

- נתוני הבדיקה של המועדים והפרשות: [Hebcal.com](https://www.hebcal.com), ברישיון [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
- חישוב שקיעת האופק מגובה (בלוח עתים לבינה) מבוסס על [KosherJava Zmanim](https://github.com/KosherJava/zmanim) מאת אליהו הרשפלד, דרך [Yitzchok/Zmanim](https://github.com/Yitzchok/Zmanim) מאת Yitzchok Gottlieb, ברישיון [LGPL 2.1](https://github.com/Yitzchok/Zmanim/blob/master/LICENSE.md).

התוכנה חינמית. תנאי השימוש ב[הסכם הרישיון](installer/License/License-he.txt).

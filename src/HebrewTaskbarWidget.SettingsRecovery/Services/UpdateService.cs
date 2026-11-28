using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using HebrewTaskbarWidget.Models;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>מידע על גרסה חדשה שזוהתה ב-GitHub Releases.</summary>
    public sealed class UpdateInfo
    {
        public string Version { get; init; } = "";
        public string DownloadUrl { get; init; } = "";
        public string ReleaseUrl { get; init; } = "";
        public string ReleaseNotes { get; init; } = "";
    }

    /// <summary>בודק ב-GitHub Releases, מוריד את מתקין ה-Inno Setup ומריץ אותו בשקט (ראו docs/מדריך-עדכונים.md).
    /// המתקין מוצא את תיקיית ההתקנה לפי AppId ולא נוגע בהגדרות או בערכות קול.</summary>
    public static class UpdateService
    {
        // המאגר שממנו יוצאות הגרסאות: בדיקת העדכונים, קישור "קוד המקור" ודף האודות
        internal const string GitHubOwner = "yosef-chai";
        private const string GitHubRepo = "Tarichon";

        /// <summary>Tarichon-Setup-&lt;גרסה&gt;.exe, השם שהקימפול של Tarichon-Setup.iss יוצר כמו שהוא.</summary>
        private static readonly Regex InstallerAssetPattern =
            new(@"^Tarichon-Setup-.*\.exe$", RegexOptions.IgnoreCase);

        /// <summary>
        /// בוחר את המתקין להורדה. ב-Release יש גם מתקין "Full" שכולל את ‎.NET (כ-64MB);
        /// מי שמעדכן כבר מריץ את התוכנה ולכן ‎.NET מותקן אצלו - מעדיפים את המתקין הרגיל.
        /// </summary>
        internal static string? SelectInstallerAssetUrl(IEnumerable<(string Name, string? Url)> assets)
        {
            List<(string Name, string? Url)> installers = assets
                .Where(a => InstallerAssetPattern.IsMatch(a.Name) && !string.IsNullOrEmpty(a.Url))
                .ToList();

            return installers.FirstOrDefault(a => !a.Name.Contains("-Full", StringComparison.OrdinalIgnoreCase)).Url
                   ?? installers.FirstOrDefault().Url;
        }

        /// <summary>כתובת דף המאגר ב-GitHub - נגזרת מאותם קבועים בדיוק ששולטים גם בבדיקת העדכונים, כדי שיהיה מקור אמת יחיד.</summary>
        public const string RepositoryUrl = $"https://github.com/{GitHubOwner}/{GitHubRepo}";

        private static readonly HttpClient Client = BuildHttpClient();

        /// <summary>עדכון שזוהה בבדיקה האחרונה (אם היה) - נשמר לזיכרון בלבד למשך ריצת התוכנה, כדי שפאנל ההגדרות יוכל להציג אותו גם אם נפתח אחרי שהבדיקה כבר רצה ברקע.</summary>
        public static UpdateInfo? AvailableUpdate { get; private set; }

        /// <summary>הבדיקה האחרונה נכשלה בגלל רשת, כדי להציג "אין חיבור" ולא "התוכנה מעודכנת".</summary>
        public static bool LastCheckWasNetworkFailure { get; private set; }

        /// <summary>מופעל כשמתגלה עדכון חדש (או כשהעדכון שהיה מפסיק להיות רלוונטי) - כדי שממשק המשתמש יוכל להתעדכן בלי לבצע polling.</summary>
        public static event EventHandler? AvailableUpdateChanged;

        private static HttpClient BuildHttpClient()
        {
            var client = new HttpClient();
            // ל-GitHub API חובה User-Agent תקין, אחרת הבקשה נדחית.
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TarichonUpdater/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.Timeout = TimeSpan.FromSeconds(20);
            return client;
        }

        /// <summary>האם עברו יותר מ-24 שעות מהבדיקה האחרונה (או שמעולם לא נבדק).</summary>
        public static bool IsDailyCheckDue()
        {
            DateTime? last = SettingsService.Current.LastUpdateCheckUtc;
            return last is null || (DateTime.UtcNow - last.Value) > TimeSpan.FromHours(24);
        }

        /// <summary>שקטה: כל כשל מחזיר null בלי הודעה. זמן הבדיקה מתעדכן בכל מקרה.</summary>
        public static async Task<UpdateInfo?> CheckForUpdateAsync()
        {
            AppSettings settings = SettingsService.Current;
            settings.LastUpdateCheckUtc = DateTime.UtcNow;
            SettingsService.Save(settings);

            LastCheckWasNetworkFailure = false;

            // בלי רשת בכלל אין טעם לפנות ל-GitHub, וידוע שזו הסיבה.
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                LastCheckWasNetworkFailure = true;
                SetAvailableUpdate(null);
                return null;
            }

            try
            {
                string url = $"https://api.github.com/repos/{GitHubOwner}/{GitHubRepo}/releases/latest";
                string json = await Client.GetStringAsync(url).ConfigureAwait(false);

                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                string tagName = root.TryGetProperty("tag_name", out JsonElement tagEl) ? tagEl.GetString() ?? "" : "";
                string versionText = tagName.TrimStart('v', 'V');

                if (!Version.TryParse(versionText, out Version? latestVersion))
                {
                    SetAvailableUpdate(null);
                    return null;
                }

                Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);

                if (latestVersion.CompareTo(currentVersion) <= 0)
                {
                    SetAvailableUpdate(null);
                    return null;
                }

                var releaseAssets = new List<(string Name, string? Url)>();
                if (root.TryGetProperty("assets", out JsonElement assets))
                {
                    foreach (JsonElement asset in assets.EnumerateArray())
                    {
                        string? name = asset.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() : null;
                        if (name is not null)
                        {
                            releaseAssets.Add((name, asset.TryGetProperty("browser_download_url", out JsonElement urlEl) ? urlEl.GetString() : null));
                        }
                    }
                }

                string? downloadUrl = SelectInstallerAssetUrl(releaseAssets);

                if (string.IsNullOrEmpty(downloadUrl))
                {
                    // יש גרסה חדשה אבל בלי מתקין בשם המצופה.
                    SetAvailableUpdate(null);
                    return null;
                }

                string releaseUrl = root.TryGetProperty("html_url", out JsonElement htmlUrlEl) ? htmlUrlEl.GetString() ?? "" : "";
                string notes = root.TryGetProperty("body", out JsonElement bodyEl) ? bodyEl.GetString() ?? "" : "";

                var info = new UpdateInfo
                {
                    Version = latestVersion.ToString(3),
                    DownloadUrl = downloadUrl!,
                    ReleaseUrl = releaseUrl,
                    ReleaseNotes = notes,
                };

                SetAvailableUpdate(info);
                return info;
            }
            catch (HttpRequestException)
            {
                // כשל תקשורת קלאסי (אין חיבור בפועל, נכשל DNS/TLS, השרת לא
                // הגיב וכו') - נחשב "אין חיבור לרשת" מבחינת המשתמש.
                LastCheckWasNetworkFailure = true;
                return null;
            }
            catch (TaskCanceledException)
            {
                // Timeout על הבקשה (ראו Client.Timeout למעלה) - כמעט תמיד
                // סימן לבעיית רשת/חיבור איטי מדי, לא לבעיה אצל GitHub עצמו.
                LastCheckWasNetworkFailure = true;
                return null;
            }
            catch
            {
                // לא בהכרח בעיית רשת, ולכן לא מסמנים "אין חיבור".
                return null;
            }
        }

        private static void SetAvailableUpdate(UpdateInfo? info)
        {
            bool changed = (AvailableUpdate?.Version != info?.Version);
            AvailableUpdate = info;
            if (changed)
            {
                AvailableUpdateChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>מורידה את קובץ המתקין תוך דיווח התקדמות (0-100). מחזירה את הנתיב המקומי של הקובץ שהורד, או null אם ההורדה נכשלה/בוטלה.</summary>
        public static async Task<string?> DownloadUpdateAsync(string downloadUrl, IProgress<double> progress, CancellationToken cancellationToken)
        {
            string tempInstallerPath = Path.Combine(Path.GetTempPath(), "Tarichon-Update-Setup.exe");

            try
            {
                using HttpResponseMessage response = await Client
                    .GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                long totalBytes = response.Content.Headers.ContentLength ?? -1;
                long readBytes = 0;

                await using Stream contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using FileStream fileStream = new(tempInstallerPath, FileMode.Create, FileAccess.Write, FileShare.None);

                var buffer = new byte[81920];
                int bytesRead;
                while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                    readBytes += bytesRead;

                    if (totalBytes > 0)
                    {
                        progress.Report(Math.Min(100.0, readBytes * 100.0 / totalBytes));
                    }
                }

                return tempInstallerPath;
            }
            catch
            {
                try
                {
                    if (File.Exists(tempInstallerPath))
                    {
                        File.Delete(tempInstallerPath);
                    }
                }
                catch
                {
                    // לא קריטי
                }

                return null;
            }
        }

        /// <summary>סקריפט PowerShell בתהליך נפרד ממתין ליציאה, מריץ את המתקין בשקט ומפעיל מחדש
        /// (בהרצה שקטה המתקין לא מפעיל, בגלל skipifsilent). בלי /DIR, כדי שיתקין לאותה תיקייה.</summary>
        public static void ApplyUpdateAndRestart(string downloadedInstallerPath)
        {
            string installDir = AppContext.BaseDirectory.TrimEnd('\\');
            string exePath = Path.Combine(installDir, "HebrewTaskbarWidget.exe");
            string scriptPath = Path.Combine(Path.GetTempPath(), "Tarichon-ApplyUpdate.ps1");
            int currentProcessId = Environment.ProcessId;

            string script =
                "$ErrorActionPreference = 'Stop'\r\n" +
                $"try {{ Wait-Process -Id {currentProcessId} -Timeout 15 }} catch {{}}\r\n" +
                "Start-Sleep -Seconds 1\r\n" +
                $"$installerPath = '{downloadedInstallerPath}'\r\n" +
                // בלי חלון, בלי תיבות הודעה, בלי הפעלה מחדש של המחשב; /SP- מדלג על שאלת "?Continue".
                "$installerArgs = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'\r\n" +
                "Start-Process -FilePath $installerPath -ArgumentList $installerArgs -Wait\r\n" +
                "Remove-Item -LiteralPath $installerPath -Force -ErrorAction SilentlyContinue\r\n" +
                $"Start-Process -FilePath '{exePath}'\r\n";

            File.WriteAllText(scriptPath, script, System.Text.Encoding.UTF8);

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            Process.Start(psi);

            Environment.Exit(0);
        }
    }
}

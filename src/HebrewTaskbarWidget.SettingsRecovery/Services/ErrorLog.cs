using System.Text;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>
    /// רישום חריגות שלא טופלו לקובץ errors.log בתיקיית ההגדרות, כדי שתקלה שנבלעה (התוכנה ממשיכה לרוץ)
    /// עדיין תשאיר עקבות. הקובץ מתחיל מחדש כשהוא עובר 256KB.
    /// </summary>
    public static class ErrorLog
    {
        private const long MaxBytes = 256 * 1024;
        private static readonly object Gate = new();

        public static string FilePath { get; private set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HebrewTaskbarWidget", "errors.log");

        /// <summary>בבדיקות: היומן נכתב לתיקיית הבדיקה ולא ליומן האמיתי של המשתמש.</summary>
        internal static void RedirectTo(string directory) => FilePath = Path.Combine(directory, "errors.log");

        public static void Write(string source, Exception? exception)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                    if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                    {
                        File.Delete(FilePath);
                    }

                    File.AppendAllText(FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}: {exception}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // אין לאן לרשום; לא מפילים את התוכנה בגלל הרישום עצמו
            }
        }
    }
}

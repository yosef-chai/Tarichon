using System.IO;
using Xunit;

namespace HebrewTaskbarWidget.Tests;

/// <summary>מריץ את HebrewTaskbarWidget.exe --ui-selftest, כי WinUI לא נטען בתהליך הבדיקות.
/// הצילומים נשמרים ב-ui-snapshots.</summary>
public class UiSelfTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    [Fact]
    public void AllInAppUiChecksPass()
    {
        string exe = FindAppExe();
        string output = Path.Combine(AppContext.BaseDirectory, "ui-snapshots");
        if (Directory.Exists(output))
        {
            Directory.Delete(output, recursive: true);
        }

        // על שולחן עבודה נפרד: החלונות של הבדיקות לא קופצים על מסך המשתמש
        int? exitCode = HiddenDesktop.Run(exe, $"--ui-selftest \"{output}\"", Path.GetDirectoryName(exe)!, Timeout);
        Assert.True(exitCode is not null, $"בדיקות הממשק לא הסתיימו תוך {Timeout.TotalMinutes} דקות");

        string resultsFile = Path.Combine(output, "results.txt");
        Assert.True(File.Exists(resultsFile), $"לא נוצר {resultsFile} (קוד יציאה {exitCode})");
        string[] lines = File.ReadAllLines(resultsFile);
        string[] failures = lines.Where(l => l.StartsWith("FAIL", StringComparison.Ordinal)).ToArray();

        Assert.True(failures.Length == 0, "בדיקות ממשק שנכשלו:\n" + string.Join("\n", failures));
        Assert.Contains(lines, l => l.StartsWith("DONE", StringComparison.Ordinal));
        Assert.True(lines.Count(l => l.StartsWith("PASS", StringComparison.Ordinal)) > 20, "רצו פחות בדיקות ממשק מהצפוי");
        Assert.Equal(0, exitCode);
    }

    /// <summary>קובץ ההרצה מבניית ה-Debug של התוכנה (x64), שנבנה לפני הבדיקות דרך ProjectReference.</summary>
    private static string FindAppExe()
    {
        string bin = Path.Combine(RepoPaths.SourceDirectory, "bin");
        string? exe = Directory.EnumerateFiles(bin, "HebrewTaskbarWidget.exe", SearchOption.AllDirectories)
            .Where(p => p.Contains(Path.DirectorySeparatorChar + "Debug" + Path.DirectorySeparatorChar)
                        && !p.Contains(Path.DirectorySeparatorChar + "publish" + Path.DirectorySeparatorChar)
                        && File.Exists(Path.Combine(Path.GetDirectoryName(p)!, "HebrewTaskbarWidget.pri")))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
        return exe ?? throw new FileNotFoundException("לא נמצאה בניית Debug של HebrewTaskbarWidget.exe תחת " + bin);
    }
}

using HebrewTaskbarWidget.Services;
using Microsoft.Win32;
using Xunit;

namespace HebrewTaskbarWidget.Tests;

/// <summary>הסתרת השעון והחזרתו, מול מפתח בדיקות ולא מול השעון האמיתי.</summary>
public class WindowsClockVisibilityServiceTests : IDisposable
{
    private const string ValueName = "ShowSystrayDateTimeValueName";
    private const string MarkerName = "OriginalShowSystrayDateTime";
    private static readonly string AdvancedPath = TestIsolation.TestClockKeyPath + @"\Advanced";
    private static readonly string StatePath = TestIsolation.TestClockKeyPath + @"\State";

    public WindowsClockVisibilityServiceTests()
    {
        Dispose();
        Registry.CurrentUser.CreateSubKey(AdvancedPath).Dispose();
    }

    public void Dispose() =>
        Registry.CurrentUser.DeleteSubKeyTree(TestIsolation.TestClockKeyPath, throwOnMissingSubKey: false);

    private static object? Value
    {
        get => Registry.GetValue(@"HKEY_CURRENT_USER\" + AdvancedPath, ValueName, null);
        set => Registry.SetValue(@"HKEY_CURRENT_USER\" + AdvancedPath, ValueName, value!);
    }

    private static object? Marker => Registry.GetValue(@"HKEY_CURRENT_USER\" + StatePath, MarkerName, null);

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    public void HideAndRestore_ReturnsToOriginal(int? original)
    {
        if (original is int value)
        {
            Value = value;
        }

        // ההסתרה השנייה לא דורסת את המקור ב-0
        Assert.True(WindowsClockVisibilityService.HideNative());
        Assert.True(WindowsClockVisibilityService.HideNative());
        Assert.Equal(0, Value);
        Assert.Equal(original ?? 2, Marker);
        Assert.False(WindowsClockVisibilityService.IsReenabledExternally());

        Assert.True(WindowsClockVisibilityService.RestoreNative());
        Assert.Equal(original, Value);
        Assert.Null(Marker);
    }

    [Fact]
    public void Restore_WithoutMarker_LeavesUserChoice()
    {
        Value = 0;
        Assert.True(WindowsClockVisibilityService.RestoreNative());
        Assert.Equal(0, Value);
    }

    [Fact]
    public void ReenabledInWindows_IsDetected_AndRestoreKeepsIt()
    {
        Value = 0;
        WindowsClockVisibilityService.HideNative();
        Value = 1;
        Assert.True(WindowsClockVisibilityService.IsReenabledExternally());

        // המקור היה מוסתר, אבל המשתמש הדליק מאז: לא מסתירים שוב
        WindowsClockVisibilityService.RestoreNative();
        Assert.Equal(1, Value);
        Assert.Null(Marker);
    }

    [Fact]
    public void Hide_AfterReenabled_RemembersLatestChoice()
    {
        Value = 0;
        WindowsClockVisibilityService.HideNative();
        Value = 1;
        WindowsClockVisibilityService.HideNative();
        WindowsClockVisibilityService.RestoreNative();
        Assert.Equal(1, Value);
    }

    [Fact]
    public void UnexpectedValueType_IsTreatedAsMissing()
    {
        Value = "לא מספר";
        Assert.True(WindowsClockVisibilityService.HideNative());
        Assert.Equal(0, Value);
        WindowsClockVisibilityService.RestoreNative();
        Assert.Null(Value);
    }

    [Fact]
    public void MissingExplorerKey_FailsWithoutMarker()
    {
        Registry.CurrentUser.DeleteSubKeyTree(AdvancedPath);
        Assert.False(WindowsClockVisibilityService.HideNative());
        Assert.Null(Marker);
        Assert.False(WindowsClockVisibilityService.IsReenabledExternally());
    }

    [Theory]
    [InlineData(19045, 0, false, WindowsClockMode.Legacy)]
    [InlineData(22000, 2500, false, WindowsClockMode.Unsupported)]
    [InlineData(22621, 2360, false, WindowsClockMode.Unsupported)]
    [InlineData(22621, 2361, false, WindowsClockMode.Native)]
    [InlineData(22631, 0, false, WindowsClockMode.Native)]
    [InlineData(26300, 0, false, WindowsClockMode.Native)]
    [InlineData(26300, 0, true, WindowsClockMode.Legacy)]
    public void ResolveMode_ByVersion(int build, int revision, bool hasClockWindow, WindowsClockMode expected) =>
        Assert.Equal(expected, WindowsClockVisibilityService.ResolveMode(build, revision, hasClockWindow));
}

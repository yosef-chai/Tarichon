using System;
using System.Threading;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>איתות בין HebrewTaskbarWidgetSettings.exe לוידג'ט הרץ: הגדרות השתנו, או יציאה.
    /// Named EventWaitHandle ולא HWND_BROADCAST, כי UIPI חוסם הודעות בשקט בין רמות הרשאה.</summary>
    public static class CrossProcessSignal
    {
        private const string SettingsChangedEventName = "HebrewTaskbarWidget_SettingsChangedEvent_9F2C6C4E";
        private const string ExitRequestEventName = "HebrewTaskbarWidget_ExitRequestEvent_9F2C6C4E";

        private static readonly EventWaitHandle SettingsChangedEvent =
            new(initialState: false, mode: EventResetMode.AutoReset, name: SettingsChangedEventName);

        private static readonly EventWaitHandle ExitRequestEvent =
            new(initialState: false, mode: EventResetMode.AutoReset, name: ExitRequestEventName);

        /// <summary>מאותת לכל התהליכים המאזינים (בפרט: הוידג'ט הראשי, אם רץ ברקע) שיש הגדרות חדשות לטעון מהדיסק.</summary>
        public static void BroadcastSettingsChanged() => SettingsChangedEvent.Set();

        /// <summary>מאותת לכל התהליכים המאזינים שיש לבצע כיבוי מלא ומסודר של הוידג'ט הראשי.</summary>
        public static void BroadcastExitRequest() => ExitRequestEvent.Set();

        /// <summary>מאזין בחוט רקע; ה-callbacks נקראים עליו, והקורא מעביר ל-UI בעצמו.
        /// לקרוא פעם אחת, מהתהליך הראשי.</summary>
        public static void StartListening(Action onSettingsChanged, Action onExitRequested)
        {
            var thread = new Thread(() =>
            {
                var handles = new WaitHandle[] { SettingsChangedEvent, ExitRequestEvent };

                while (true)
                {
                    int index = WaitHandle.WaitAny(handles);

                    if (index == 0)
                    {
                        onSettingsChanged();
                    }
                    else if (index == 1)
                    {
                        onExitRequested();
                    }
                }
            })
            {
                IsBackground = true,
                Name = "TarichonCrossProcessSignalListener",
            };

            thread.Start();
        }
    }
}

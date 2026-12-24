using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using HebrewTaskbarWidget.Interop;
using Color = Windows.UI.Color;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>
    /// צבע שורת המשימות כפי שהוא נראה על המסך. שקיפות ותמונת הרקע משפיעות עליו, ולכן אי אפשר
    /// לקבוע אותו מראש: דוגמים כמה פיקסלים צמוד לשעון של Windows, משני צדיו.
    /// </summary>
    public static class TaskbarColorSampler
    {
        private const uint SrcCopy = 0x00CC0020;
        private const uint InvalidColor = 0xFFFFFFFF;

        public static bool TrySample(RECT clock, out Color color)
        {
            color = default;
            IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero || !NativeMethods.GetWindowRect(tray, out RECT taskbar) || taskbar.Height < 12)
            {
                return false;
            }

            // שורות קרובות לקצה העליון והתחתון, מעל ומתחת לסמלים
            int[] rows = { taskbar.Top + 3, taskbar.Top + 5, taskbar.Bottom - 5, taskbar.Bottom - 3 };
            int[] columns = { clock.Left - 3, clock.Right + 3 };
            var samples = new List<uint>();

            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr memory = CreateCompatibleDC(screen);
            IntPtr bitmap = CreateCompatibleBitmap(screen, 1, taskbar.Height);
            IntPtr previous = SelectObject(memory, bitmap);
            try
            {
                foreach (int x in columns.Where(x => x >= taskbar.Left && x < taskbar.Right))
                {
                    // העתקה אחת לכל עמודה: GetPixel ישירות מהמסך איטי
                    if (!BitBlt(memory, 0, 0, 1, taskbar.Height, screen, x, taskbar.Top, SrcCopy))
                    {
                        continue;
                    }

                    foreach (int y in rows)
                    {
                        // רק פיקסל של שורת המשימות עצמה, לא של חלון שמכסה אותה
                        IntPtr window = NativeMethods.WindowFromPoint(new NativeMethods.POINT { X = x, Y = y });
                        if (NativeMethods.GetAncestor(window, NativeMethods.GA_ROOT) != tray)
                        {
                            continue;
                        }

                        uint pixel = GetPixel(memory, 0, y - taskbar.Top);
                        if (pixel != InvalidColor)
                        {
                            samples.Add(pixel);
                        }
                    }
                }
            }
            finally
            {
                SelectObject(memory, previous);
                DeleteObject(bitmap);
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }

            if (samples.Count < 3)
            {
                return false;
            }

            color = Median(samples);
            return true;
        }

        /// <summary>חציון לכל ערוץ, כדי שפיקסל חריג (הדגשה של סמל) לא ישפיע. הקלט בפורמט COLORREF.</summary>
        internal static Color Median(IReadOnlyCollection<uint> pixels)
        {
            byte Channel(int shift)
            {
                byte[] values = pixels.Select(p => (byte)(p >> shift)).OrderBy(v => v).ToArray();
                return values[values.Length / 2];
            }

            return new Color { A = 255, R = Channel(0), G = Channel(8), B = Channel(16) };
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint rop);

        [DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr hdc, int x, int y);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);
    }
}

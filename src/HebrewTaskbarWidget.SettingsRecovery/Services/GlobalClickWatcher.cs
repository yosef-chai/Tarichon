using System;
using HebrewTaskbarWidget.Interop;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>Hook גלובלי (WH_MOUSE_LL) שמזהה לחיצה בכל תוכנה, כי לחלונות הצפים אין Deactivated אמין.
    /// לחיצה בתוך חלון מוגן או צאצא שלו לא נחשבת לחיצה בחוץ.</summary>
    public sealed class GlobalClickWatcher : IDisposable
    {
        private readonly NativeMethods.LowLevelMouseProc _proc;
        private readonly Action _onClickOutside;
        private readonly Func<IntPtr[]> _getProtectedRootHandles;
        private readonly Func<int, int, bool>? _onRightClickAt;
        private IntPtr _hookHandle;
        private bool _disposed;

        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;

        /// <summary>getProtectedRootHandles נקרא בכל לחיצה, כי החלון המוגן עשוי להשתנות.
        /// onRightClickAt מקבל קואורדינטות פיזיות ומחזיר true כדי לבלוע את הלחיצה.</summary>
        public GlobalClickWatcher(Action onClickOutside, Func<IntPtr[]> getProtectedRootHandles, Func<int, int, bool>? onRightClickAt = null)
        {
            _onClickOutside = onClickOutside;
            _getProtectedRootHandles = getProtectedRootHandles;
            _onRightClickAt = onRightClickAt;
            _proc = HookCallback;
            _hookHandle = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _proc, IntPtr.Zero, 0);
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            // חריגה שחוצה את גבול ה-native מפילה את כל התהליך, ולכן הכל בתוך try/catch.
            try
            {
                return HookCallbackCore(nCode, wParam, lParam);
            }
            catch
            {
                return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
            }
        }

        private IntPtr HookCallbackCore(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && (wParam.ToInt32() == WM_LBUTTONDOWN || wParam.ToInt32() == WM_RBUTTONDOWN))
            {
                var hookStruct = System.Runtime.InteropServices.Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);

                if (wParam.ToInt32() == WM_RBUTTONDOWN && _onRightClickAt is not null)
                {
                    bool shouldSwallow = _onRightClickAt(hookStruct.pt.X, hookStruct.pt.Y);
                    if (shouldSwallow)
                    {
                        // בלי CallNextHookEx: הלחיצה נבלעת ולא מגיעה לחלון שמתחת.
                        return (IntPtr)1;
                    }
                }

                IntPtr clickedWindow = NativeMethods.WindowFromPoint(hookStruct.pt);
                IntPtr clickedRoot = NativeMethods.GetAncestor(clickedWindow, NativeMethods.GA_ROOT);

                bool isInsideProtected = false;
                foreach (IntPtr protectedHandle in _getProtectedRootHandles())
                {
                    if (protectedHandle != IntPtr.Zero && (clickedWindow == protectedHandle || clickedRoot == protectedHandle))
                    {
                        isInsideProtected = true;
                        break;
                    }
                }

                if (!isInsideProtected)
                {
                    _onClickOutside();
                }
            }

            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_hookHandle != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_hookHandle);
                _hookHandle = IntPtr.Zero;
            }
        }
    }
}

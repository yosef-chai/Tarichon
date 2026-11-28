using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>
    /// מסכת קלט לשדות H:MM / HH:MM: תמיד ספרה אחת בחורה, הקלדה מחליפה אותה ומתקדמת, ':' לא נמחק.
    /// דקות 00-59, ובתבנית HH:MM (שעון) גם שעות 00-23.
    /// </summary>
    internal static class TimeMaskTextBoxBehavior
    {
        // הטקסט נקבע כאן בקוד; כל שינוי אחר בזמן שהשדה בפוקוס (הקלדה חופשית, גרירה, IME) נחסם
        [ThreadStatic]
        private static bool s_settingText;

        public static void Attach(TextBox textBox)
        {
            textBox.FlowDirection = FlowDirection.LeftToRight;
            textBox.PreviewKeyDown += OnPreviewKeyDown;
            textBox.BeforeTextChanging += OnBeforeTextChanging;
            textBox.Paste += (_, e) => e.Handled = true;
            textBox.GotFocus += (_, _) => SelectDigitNear(textBox, 0);
            textBox.SelectionChanged += OnSelectionChanged;
        }

        private static void OnBeforeTextChanging(TextBox tb, TextBoxBeforeTextChangingEventArgs e)
        {
            if (!s_settingText && tb.FocusState != FocusState.Unfocused)
            {
                e.Cancel = true;
            }
        }

        // לחיצה או גרירה בעכבר: חוזרים לבחירה של ספרה אחת
        private static void OnSelectionChanged(object sender, RoutedEventArgs e)
        {
            var tb = (TextBox)sender;
            if (!s_settingText && tb.FocusState != FocusState.Unfocused && tb.SelectionLength != 1)
            {
                SelectDigitNear(tb, tb.SelectionStart);
            }
        }

        private static void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            var tb = (TextBox)sender;
            VirtualKey key = e.Key;

            if (key is VirtualKey.Back or VirtualKey.Delete)
            {
                int pos = CurrentDigitIndex(tb);
                if (pos >= 0)
                {
                    ReplaceDigit(tb, pos, '0');
                }

                e.Handled = true;
                return;
            }

            if (key is VirtualKey.Left or VirtualKey.Right)
            {
                int pos = CurrentDigitIndex(tb);
                if (pos >= 0)
                {
                    int step = key == VirtualKey.Right ? 1 : -1;
                    int next = pos + step;
                    if (next >= 0 && next < tb.Text.Length && tb.Text[next] == ':')
                    {
                        next += step;
                    }

                    SelectDigitNear(tb, Math.Clamp(next, 0, tb.Text.Length - 1));
                }

                e.Handled = true;
                return;
            }

            char? digit = key switch
            {
                >= VirtualKey.Number0 and <= VirtualKey.Number9 when !IsShiftDown() => (char)('0' + (key - VirtualKey.Number0)),
                >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9 => (char)('0' + (key - VirtualKey.NumberPad0)),
                _ => null,
            };

            if (digit is char d)
            {
                int pos = CurrentDigitIndex(tb);
                if (pos >= 0 && IsValidDigitForPosition(tb, pos, d))
                {
                    ReplaceDigit(tb, pos, d);
                    AdvanceToNextDigit(tb, pos);
                }

                e.Handled = true;
            }
        }

        private static bool IsShiftDown() =>
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        /// <summary>עשרות הדקות 0-5 תמיד; בתבנית HH:MM גם השעות עד 23.</summary>
        private static bool IsValidDigitForPosition(TextBox tb, int pos, char digit)
        {
            if (pos > 0 && tb.Text[pos - 1] == ':')
            {
                return digit <= '5';
            }

            if (tb.Text.IndexOf(':') == 2)
            {
                if (pos == 0)
                {
                    return digit <= '2';
                }

                if (pos == 1 && tb.Text[0] == '2')
                {
                    return digit <= '3';
                }
            }

            return true;
        }

        private static int CurrentDigitIndex(TextBox tb)
        {
            if (tb.Text.Length == 0)
            {
                return -1;
            }

            int pos = Math.Clamp(tb.SelectionStart, 0, tb.Text.Length - 1);
            if (tb.Text[pos] == ':')
            {
                pos = pos + 1 < tb.Text.Length ? pos + 1 : pos - 1;
            }

            return pos >= 0 && pos < tb.Text.Length && tb.Text[pos] != ':' ? pos : -1;
        }

        private static void ReplaceDigit(TextBox tb, int index, char digit)
        {
            char[] chars = tb.Text.ToCharArray();
            chars[index] = digit;
            SetText(tb, new string(chars));
            Select(tb, index);
        }

        private static void AdvanceToNextDigit(TextBox tb, int fromIndex)
        {
            int next = fromIndex + 1;
            if (next < tb.Text.Length && tb.Text[next] == ':')
            {
                next += 1;
            }

            Select(tb, next < tb.Text.Length ? next : fromIndex);
        }

        private static void SelectDigitNear(TextBox tb, int index)
        {
            if (tb.Text.Length == 0)
            {
                return;
            }

            int pos = Math.Clamp(index, 0, tb.Text.Length - 1);
            if (tb.Text[pos] == ':')
            {
                pos = pos + 1 < tb.Text.Length ? pos + 1 : pos - 1;
            }

            Select(tb, Math.Max(pos, 0));
        }

        private static void SetText(TextBox tb, string text)
        {
            s_settingText = true;
            try
            {
                tb.Text = text;
            }
            finally
            {
                s_settingText = false;
            }
        }

        private static void Select(TextBox tb, int index)
        {
            s_settingText = true;
            try
            {
                tb.Select(index, 1);
            }
            finally
            {
                s_settingText = false;
            }
        }
    }
}

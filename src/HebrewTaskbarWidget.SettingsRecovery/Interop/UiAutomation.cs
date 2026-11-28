using System.Runtime.InteropServices;

namespace HebrewTaskbarWidget.Interop.Uia
{
    // לקוח UI Automation מינימלי מעל COM, רק למה ש-TaskbarClockLocator צריך.
    // הממשקים לפי סדר ה-vtable ב-UIAutomationClient.h; מתודות שלא בשימוש הן מקומות שמורים (_n).

    internal enum TreeScope
    {
        Element = 1,
        Children = 2,
        Descendants = 4,
    }

    internal readonly record struct UiaRect(double Left, double Top, double Width, double Height)
    {
        public double Right => Left + Width;
        public double Bottom => Top + Height;
        public bool IsEmpty => Width <= 0 || Height <= 0;
    }

    internal sealed class PropertyCondition
    {
        internal PropertyCondition(int propertyId, object value)
        {
            PropertyId = propertyId;
            Value = value;
        }

        internal int PropertyId { get; }
        internal object Value { get; }
    }

    internal static class ControlType
    {
        public const int Button = 50000;
    }

    internal sealed class AutomationElement
    {
        public const int ControlTypeProperty = 30003;
        private const int BoundingRectangleProperty = 30001;
        private const int NameProperty = 30005;
        private const int AutomationIdProperty = 30011;

        private static IUIAutomation? _automation;
        private readonly IUIAutomationElement _element;

        private AutomationElement(IUIAutomationElement element) => _element = element;

        /// <summary>הערכים הנוכחיים של האלמנט. כל קריאה פונה לתהליך המארח וזורקת COMException אם האלמנט נעלם.</summary>
        public AutomationElement Current => this;

        public string Name => _element.GetCurrentPropertyValue(NameProperty) as string ?? string.Empty;

        public string AutomationId => _element.GetCurrentPropertyValue(AutomationIdProperty) as string ?? string.Empty;

        public UiaRect BoundingRectangle =>
            _element.GetCurrentPropertyValue(BoundingRectangleProperty) is double[] { Length: 4 } r
                ? new UiaRect(r[0], r[1], r[2], r[3])
                : default;

        private static IUIAutomation Automation => _automation ??= (IUIAutomation)new CUIAutomation();

        public static AutomationElement? FromHandle(IntPtr hwnd) =>
            Automation.ElementFromHandle(hwnd) is { } e ? new AutomationElement(e) : null;

        public List<AutomationElement> FindAll(TreeScope scope, PropertyCondition condition)
        {
            IUIAutomationCondition uiaCondition = Automation.CreatePropertyCondition(condition.PropertyId, condition.Value);
            IUIAutomationElementArray? found = _element.FindAll(scope, uiaCondition);
            var result = new List<AutomationElement>();
            if (found is null)
            {
                return result;
            }

            int count = found.Length;
            for (int i = 0; i < count; i++)
            {
                result.Add(new AutomationElement(found.GetElement(i)));
            }

            return result;
        }
    }

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
    internal class CUIAutomation
    {
    }

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomation
    {
        void _0(); void _1(); void _2();

        IUIAutomationElement ElementFromHandle(IntPtr hwnd);

        void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
        void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();

        IUIAutomationCondition CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationElement
    {
        void _0(); void _1(); void _2();

        IUIAutomationElementArray FindAll(TreeScope scope, IUIAutomationCondition condition);

        void _4(); void _5(); void _6();

        [return: MarshalAs(UnmanagedType.Struct)]
        object GetCurrentPropertyValue(int propertyId);
    }

    [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationCondition
    {
    }

    [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IUIAutomationElementArray
    {
        int Length { get; }

        IUIAutomationElement GetElement(int index);
    }
}

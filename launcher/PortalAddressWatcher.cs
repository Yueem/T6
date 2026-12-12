using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace T6Launcher;

internal static class PortalAddressWatcher
{
    private const string PortalHost = "www.zhaijidi.com";
    private static readonly Condition AddressBar = new AndCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
        new OrCondition(
            new PropertyCondition(AutomationElement.AutomationIdProperty, "addressEditBox"),
            new PropertyCondition(AutomationElement.AutomationIdProperty, "addressBar"),
            new PropertyCondition(AutomationElement.NameProperty, "Address and search bar"),
            new PropertyCondition(AutomationElement.NameProperty, "Address bar"),
            new PropertyCondition(AutomationElement.NameProperty, "地址和搜索栏"),
            new PropertyCondition(AutomationElement.NameProperty, "地址栏"),
            new PropertyCondition(AutomationElement.NameProperty, "網址列和搜尋列"),
            new PropertyCondition(AutomationElement.NameProperty, "網址列"),
            new PropertyCondition(AutomationElement.NameProperty, "搜尋或輸入網址"),
            new PropertyCondition(AutomationElement.NameProperty, "搜索或输入网址")));

    internal static Task<bool> WaitForMemberAsync(string startupTitle, CancellationToken cancellation) =>
        Task.Run(() => ObserveAsync(startupTitle, cancellation), cancellation);

    private static async Task<bool> ObserveAsync(string title, CancellationToken cancellation)
    {
        var elapsed = Stopwatch.StartNew();
        IntPtr handle = IntPtr.Zero;
        AutomationElement? addressBar = null;
        TimeSpan? onMemberPageSince = null;
        while (elapsed.Elapsed < TimeSpan.FromSeconds(45))
        {
            cancellation.ThrowIfCancellationRequested();
            if (handle == IntPtr.Zero)
            {
                handle = FindStartupWindow(title);
                if (handle == IntPtr.Zero && elapsed.Elapsed > TimeSpan.FromSeconds(12))
                    return false;
            }

            if (handle != IntPtr.Zero)
            {
                if (!IsWindow(handle))
                    return false;

                string? address = null;
                try
                {
                    addressBar ??= AutomationElement.FromHandle(handle).FindFirst(TreeScope.Descendants, AddressBar);
                    if (addressBar is not null
                        && addressBar.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern)
                        && pattern is ValuePattern value
                        && !addressBar.Current.HasKeyboardFocus)
                        address = value.Current.Value;
                }
                catch (Exception error) when (error is ElementNotAvailableException or InvalidOperationException or COMException)
                {
                    addressBar = null;
                }

                if (IsMemberAddress(address))
                {
                    onMemberPageSince ??= elapsed.Elapsed;
                    // Give the same-tab extension time to finish before using the launcher fallback.
                    if (elapsed.Elapsed - onMemberPageSince >= TimeSpan.FromSeconds(1.5))
                        return true;
                }
                else
                {
                    onMemberPageSince = null;
                    if (TryParseAddress(address, out var other) && other.Host != PortalHost
                        && other.Host != "127.0.0.1")
                        return false;
                }
            }

            await Task.Delay(150, cancellation).ConfigureAwait(false);
        }
        return false;
    }

    internal static bool IsMemberAddress(string? address) =>
        TryParseAddress(address, out var path) && path.Host == PortalHost
        && path.IsDefaultPort && path.UserInfo.Length == 0 && path.AbsolutePath == "/user/index.do";

    private static bool TryParseAddress(string? address, out Uri result)
    {
        result = null!;
        if (string.IsNullOrWhiteSpace(address))
            return false;
        var text = address.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return false;
        result = uri;
        return true;
    }

    private static IntPtr FindStartupWindow(string title)
    {
        IntPtr result = IntPtr.Zero;
        _ = EnumWindows((handle, _) =>
        {
            var caption = new StringBuilder(260);
            if (GetWindowText(handle, caption, caption.Capacity) == 0
                || !caption.ToString().Contains(title, StringComparison.Ordinal))
                return true;
            result = handle;
            return false;
        }, IntPtr.Zero);
        return result;
    }

    private delegate bool EnumerateWindow(IntPtr window, IntPtr context);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumerateWindow callback, IntPtr context);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr window, StringBuilder title, int size);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);
}

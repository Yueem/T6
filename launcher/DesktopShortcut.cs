using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CSharp.RuntimeBinder;

namespace T6Launcher;

internal static class DesktopShortcut
{
    private const string Description = "第六大陸玩家啟動器（由 T6 Launcher 建立）";

    internal static void CreateOnFirstRun()
    {
        string? executable = Environment.ProcessPath;
        if (executable is null)
            return;
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, ".t6-installed")))
            return;

        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desktop))
                return;

            // Remember each launcher location, so deleting its shortcut is respected and moving it can update the link.
            var pathKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(executable.ToUpperInvariant())));
            var history = Path.Combine(GameSetup.DataPath, "DesktopShortcuts");
            var marker = Path.Combine(history, pathKey);
            if (File.Exists(marker))
                return;

            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
                return;
            object? shell = Activator.CreateInstance(shellType);
            if (shell is null)
                return;

            try
            {
                foreach (string name in new[] { T("第六大陸.lnk"), T("第六大陸（T6 Launcher）.lnk") })
                {
                    if (!TrySave((dynamic)shell, Path.Combine(desktop, name), executable))
                        continue;

                    Directory.CreateDirectory(history);
                    File.WriteAllText(marker, "");
                    break;
                }
            }
            finally
            {
                Release(shell);
            }
        }
        catch (Exception error) when (error is COMException or RuntimeBinderException or IOException
            or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // A restricted or unavailable desktop must never prevent the launcher from opening.
            Debug.WriteLine(error.Message);
        }
    }

    private static bool TrySave(dynamic shell, string path, string executable)
    {
        bool exists = File.Exists(path);
        dynamic shortcut = shell.CreateShortcut(path);
        try
        {
            if (exists)
            {
                if (string.Equals((string)shortcut.TargetPath, executable, StringComparison.OrdinalIgnoreCase))
                    return true;
                if ((string)shortcut.Description != Description && (string)shortcut.Description != T(Description))
                    return false;
            }

            shortcut.TargetPath = executable;
            shortcut.WorkingDirectory = Path.GetDirectoryName(executable)!;
            shortcut.IconLocation = executable + ",0";
            shortcut.Description = T(Description);
            shortcut.Save();
            return true;
        }
        finally
        {
            Release((object)shortcut);
        }
    }

    private static void Release(object instance)
    {
        if (Marshal.IsComObject(instance))
            Marshal.FinalReleaseComObject(instance);
    }
}

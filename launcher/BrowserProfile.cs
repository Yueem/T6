using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace T6Launcher;

internal static class BrowserProfile
{
    // The first-run dialog in 360Chrome 13.5.2036.0 reads these 11 profile preferences.
    private const string ToolbarDefaults = """
        {
          "show_360avatar": false,
          "browser": {
            "show_home_button": false,
            "show_download_button": false,
            "show_bookmark_menubutton": false,
            "show_restore_webpage_button": false,
            "show_history_button": false,
            "show_extensions_bar_button": false,
            "show_tab_manager_button": false,
            "show_skin_button": false
          },
          "search_box": { "show": false },
          "bookmark_bar": { "show_on_all_tabs": false }
        }
        """;

    private const string NewProfileDefaults = $$"""
        {
          "homepage": "{{LoginHandoff.PortalHome}}",
          "homepage_is_newtabpage": false,
          "session": { "restore_on_startup": 0 },
          "show_search_hotspot": false,
          "browser": { "check_default_browser_satrt": false },
          "locationbar": { "autocomplete_with_360recommended": false }
        }
        """;

    internal static void PrepareDefaults(string profile, string browserPath)
    {
        string complete = Path.Combine(profile, ".t6-toolbar-v044");
        if (File.Exists(complete))
            return;
        string state = Path.Combine(profile, "Local State");
        string defaults = Path.Combine(profile, "Default");
        string preferences = Path.Combine(defaults, "Preferences");
        string securePreferences = Path.Combine(defaults, "Secure Preferences");

        try
        {
            using var gate = new Mutex(false, @"Local\T6Launcher.BrowserProfile");
            try
            {
                if (!gate.WaitOne(TimeSpan.FromSeconds(2)))
                    return;
            }
            catch (AbandonedMutexException) { }

            try
            {
                if (File.Exists(complete) || IsBrowserRunning(browserPath))
                    return;

                bool fresh = !File.Exists(state) && !File.Exists(preferences) && !File.Exists(securePreferences);
                var browserState = ReadObject(state);
                var browserPreferences = ReadObject(preferences);
                if (fresh)
                    ApplyDefaults(browserPreferences, JsonNode.Parse(NewProfileDefaults)!.AsObject());
                ApplyDefaults(browserPreferences, JsonNode.Parse(ToolbarDefaults)!.AsObject());

                // 360 uses Local State for the standard, extended and menu tours.
                // Its own tour-completion handlers set these flags to false.
                browserState["first_jisu13_jijian_skin"] = false;
                browserState["first_jisu13_jijian_skin_ex"] = false;
                browserState["first_jisu13_jijian_menu"] = false;

                Directory.CreateDirectory(defaults);
                WriteObject(preferences, browserPreferences);
                WriteObject(state, browserState);
                using var marker = File.Open(complete, FileMode.CreateNew);
            }
            finally { gate.ReleaseMutex(); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine("Could not initialize the game browser preferences: " + error.GetType().Name);
        }
    }

    private static bool IsBrowserRunning(string browserPath)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(browserPath));
        foreach (var process in processes)
            process.Dispose();
        return processes.Length != 0;
    }

    private static JsonObject ReadObject(string path)
    {
        if (!File.Exists(path))
            return new JsonObject();
        return JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new JsonException("Invalid browser preferences.");
    }

    private static void ApplyDefaults(JsonObject target, JsonObject changes)
    {
        foreach (var (key, value) in changes)
        {
            if (value is JsonObject children)
            {
                if (target[key] is not JsonObject childTarget)
                {
                    childTarget = new JsonObject();
                    target[key] = childTarget;
                }
                ApplyDefaults(childTarget, children);
            }
            else
            {
                target[key] = value?.DeepClone();
            }
        }
    }

    private static void WriteObject(string path, JsonObject value)
    {
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, value.ToJsonString());
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(pending); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}

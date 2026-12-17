using System.Diagnostics;

namespace T6Launcher;

internal static class BrowserProfile
{
    // These keys match 360Chrome 13.5.2036.0's options page, including its "satrt" spelling.
    private const string Defaults = $$"""
        {
          "homepage": "{{LoginHandoff.PortalHome}}",
          "homepage_is_newtabpage": false,
          "session": { "restore_on_startup": 0 },
          "show_360avatar": false,
          "show_search_hotspot": false,
          "browser": {
            "show_home_button": false,
            "show_download_button": false,
            "show_bookmark_menubutton": false,
            "show_restore_webpage_button": false,
            "check_default_browser_satrt": false
          },
          "search_box": { "show": false },
          "locationbar": { "autocomplete_with_360recommended": false },
          "bookmark_bar": { "show_on_all_tabs": false }
        }
        """;

    internal static void PrepareDefaults(string profile)
    {
        string state = Path.Combine(profile, "Local State");
        string defaults = Path.Combine(profile, "Default");
        string preferences = Path.Combine(defaults, "Preferences");
        string securePreferences = Path.Combine(defaults, "Secure Preferences");
        if (File.Exists(state) || File.Exists(preferences) || File.Exists(securePreferences))
            return;

        string pending = preferences + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(defaults);
            File.WriteAllText(pending, Defaults);
            if (!File.Exists(state) && !File.Exists(securePreferences))
                File.Move(pending, preferences, overwrite: false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine("Could not initialize the game browser preferences: " + error.GetType().Name);
        }
        finally
        {
            try { File.Delete(pending); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}

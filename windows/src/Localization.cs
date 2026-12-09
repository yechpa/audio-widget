using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;

internal static class Loc
{
    public const string Auto = "auto";
    public const string English = "en";
    public const string French = "fr";
    private const string SettingsFile = "language.txt";

    private static readonly IReadOnlyDictionary<string, string> EnglishCatalog =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            { "WindowTitle", "Audio widget" },
            { "Output", "OUTPUT" },
            { "Input", "INPUT" },
            { "None", "None" },
            { "Calls", "calls: {0}" },
            { "Quit", "Quit" },
            { "Opacity", "Opacity" },
            { "Percentage", "{0} %" },
            { "StartWithWindows", "Start with Windows" },
            { "StartAtLogin", "Start at login" },
            { "OpenSoundSettings", "Open Sound settings" },
            { "SoundSettingsFailed", "Could not open Sound settings." },
            { "DeviceChangeFailed", "Could not change the audio device." },
            { "NoActiveDevice", "No active audio device" },
            { "Process", "Process {0}" },
            { "Stream", "Stream" },
            { "Language", "Language" },
            { "Automatic", "Automatic" },
            { "English", "English" },
            { "French", "Français" },
            { "AppRow", "● {0}" },
            { "AppOnDevice", "● {0} → {1}" },
            { "Teams", "Teams" },
            { "WhatsApp", "WhatsApp" },
            { "Chrome", "Chrome" },
            { "Edge", "Edge" },
            { "Brave", "Brave" },
            { "WebView2", "WebView2" },
            { "WarningSymbol", "⚠" },
            { "DropdownSymbol", "▾" },
            { "SettingsSymbol", "⚙" },
            { "CloseSymbol", "✕" },
            { "Ellipsis", "…" }
        });

    private static readonly IReadOnlyDictionary<string, string> FrenchCatalog =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
        {
            { "WindowTitle", "Widget audio" },
            { "Output", "SORTIE" },
            { "Input", "MICRO" },
            { "None", "Aucun" },
            { "Calls", "appels : {0}" },
            { "Quit", "Quitter" },
            { "Opacity", "Opacité" },
            { "Percentage", "{0} %" },
            { "StartWithWindows", "Lancer au démarrage de Windows" },
            { "StartAtLogin", "Lancer à l’ouverture de session" },
            { "OpenSoundSettings", "Ouvrir le panneau Son" },
            { "SoundSettingsFailed", "Impossible d’ouvrir le panneau Son." },
            { "DeviceChangeFailed", "Impossible de changer le périphérique audio." },
            { "NoActiveDevice", "Aucun périphérique actif" },
            { "Process", "Processus {0}" },
            { "Stream", "Flux" },
            { "Language", "Langue" },
            { "Automatic", "Automatique" },
            { "English", "English" },
            { "French", "Français" },
            { "AppRow", "● {0}" },
            { "AppOnDevice", "● {0} → {1}" },
            { "Teams", "Teams" },
            { "WhatsApp", "WhatsApp" },
            { "Chrome", "Chrome" },
            { "Edge", "Edge" },
            { "Brave", "Brave" },
            { "WebView2", "WebView2" },
            { "WarningSymbol", "⚠" },
            { "DropdownSymbol", "▾" },
            { "SettingsSymbol", "⚙" },
            { "CloseSymbol", "✕" },
            { "Ellipsis", "…" }
        });

    private static string setting = Auto;

    public static string Setting
    {
        get { return setting; }
        set { setting = Normalize(value); }
    }

    public static string CurrentLanguage
    {
        get { return Resolve(Setting, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName); }
    }

    public static string Resolve(string setting, string systemLanguage)
    {
        string choice = Normalize(setting);
        if (choice != Auto)
            return choice;

        return systemLanguage != null && systemLanguage.StartsWith(French, StringComparison.OrdinalIgnoreCase)
            ? French : English;
    }

    public static IReadOnlyDictionary<string, string> Catalog(string language)
    {
        return language == French ? FrenchCatalog : EnglishCatalog;
    }

    public static string T(string key)
    {
        return Catalog(CurrentLanguage)[key];
    }

    public static string T(string key, params object[] arguments)
    {
        return string.Format(CultureInfo.CurrentCulture, T(key), arguments);
    }

    public static void Load()
    {
        Setting = Auto;
        try
        {
            string path = WidgetSettings.GetSettingPath(SettingsFile);
            if (path != null)
                Setting = File.ReadAllText(path).Trim();
        }
        catch (Exception)
        {
            // Use the system language when the setting is unavailable.
        }
    }

    public static void Save()
    {
        WidgetSettings.SaveSetting(SettingsFile, Setting);
    }

    private static string Normalize(string value)
    {
        return value == English || value == French ? value : Auto;
    }
}

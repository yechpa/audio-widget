using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Threading;

internal static class Tests
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);

        try
        {
            if (args.Length > 0 && string.Equals(args[0], "probe", StringComparison.OrdinalIgnoreCase))
            {
                PrintProbe();
                return 0;
            }

            if (args.Length > 0 && string.Equals(args[0], "realign", StringComparison.OrdinalIgnoreCase))
            {
                Device[] outputs = AudioReader.ReadDefaultsByRole(false);
                Device[] inputs = AudioReader.ReadDefaultsByRole(true);
                bool outputsOk = RealignDefaults("Sortie", outputs);
                bool inputsOk = RealignDefaults("Micro", inputs);
                return outputsOk && inputsOk ? 0 : 1;
            }

            CheckLanguageResolution();
            CheckCatalogs();
            CheckLocalizedView("fr", "SORTIE", "MICRO", "Aucun", "appels : ", "Processus 42");
            CheckLocalizedView("en", "OUTPUT", "INPUT", "None", "calls: ", "Process 42");
            CheckChangingLanguage();
            // control.exe ouvre rien si l'argument contient des guillemets.
            Check.Equal("mmsys.cpl,,1", SoundPanel.Arguments);
            CheckPlacement();
            CheckCloseButtonPlacement();
            CheckDeviceLists();
            CheckDeviceSwitching();
            CheckPolicyConfigSlots();
            CheckOpacity();
            Console.WriteLine("Tous les tests passent.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void PrintProbe()
    {
        Loc.Setting = "fr";
        Snapshot snapshot = AudioReader.Read();
        PrintDefault("Sortie par défaut", snapshot.DefaultOutput);
        PrintDefault("Sortie de communication", snapshot.CommOutput);
        PrintDefault("Micro par défaut", snapshot.DefaultInput);
        PrintDefault("Micro de communication", snapshot.CommInput);

        foreach (Usage usage in snapshot.Usages)
        {
            Console.WriteLine("{0} : {1} (PID {2}) → {3}", usage.IsInput ? "Micro" : "Sortie",
                usage.AppName, usage.ProcessId, usage.Device.Name);
        }

        if (snapshot.Usages.Count == 0)
            Console.WriteLine("Aucune session audio active.");
    }

    private static void PrintDefault(string label, Device device)
    {
        Console.WriteLine("{0} : {1}", label, device == null ? "Aucun" : device.Name);
    }

    private static bool RealignDefaults(string label, Device[] defaults)
    {
        bool success = true;
        for (int role = 0; role < defaults.Length; role++)
        {
            Device device = defaults[role];
            if (device == null)
            {
                Console.WriteLine("{0}, rôle {1} : aucun périphérique par défaut.", label, role);
                continue;
            }

            bool applied = PolicyConfig.SetDefaultForRole(device.Id, role);
            Console.WriteLine("{0}, rôle {1} : {2} ({3})", label, role, device.Name, applied ? "OK" : "échec");
            success &= applied;
        }

        return success;
    }

    private static void CheckLanguageResolution()
    {
        Check.Equal("fr", Loc.Resolve("auto", "fr"));
        Check.Equal("fr", Loc.Resolve("auto", "fr-CA"));
        Check.Equal("fr", Loc.Resolve("auto", "FR-FR"));
        Check.Equal("en", Loc.Resolve("auto", "de-DE"));
        Check.Equal("en", Loc.Resolve("auto", null));
        Check.Equal("en", Loc.Resolve("en", "fr"));
        Check.Equal("fr", Loc.Resolve("fr", "en"));
        Check.Equal("fr", Loc.Resolve("unknown", "fr"));
        Check.Equal("en", Loc.Resolve("unknown", "en"));
        Check.Equal("fr", Loc.Resolve(null, "fr"));
        Check.Equal("en", Loc.Resolve("", "en"));

        Check.Equal("auto", Loc.Setting);
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("fr-CA");
            Check.Equal("fr", Loc.CurrentLanguage);
            Loc.Setting = "unknown";
            Check.Equal("auto", Loc.Setting);
            Check.Equal("fr", Loc.CurrentLanguage);
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            Check.Equal("en", Loc.CurrentLanguage);
        }
        finally
        {
            Thread.CurrentThread.CurrentUICulture = previousCulture;
        }
    }

    private static void CheckCatalogs()
    {
        var english = Loc.Catalog("en");
        var french = Loc.Catalog("fr");
        Check.Equal(true, english.Count > 0);
        Check.Equal(true, new HashSet<string>(english.Keys).SetEquals(french.Keys));
        foreach (string key in english.Keys)
        {
            Check.Equal(key, string.IsNullOrWhiteSpace(english[key]) ? null : key);
            Check.Equal(key, string.IsNullOrWhiteSpace(french[key]) ? null : key);
        }

        Loc.Setting = "fr";
        CheckMenuText("Langue", "Automatique", "Quitter", "Opacité", "Lancer au démarrage de Windows",
            "Ouvrir le panneau Son", "Flux", "Lancer à l’ouverture de session", "Aucun périphérique actif");
        Check.Equal("Impossible d’ouvrir le panneau Son.", Loc.T("SoundSettingsFailed"));
        Check.Equal("Impossible de changer le périphérique audio.", Loc.T("DeviceChangeFailed"));
        Loc.Setting = "en";
        CheckMenuText("Language", "Automatic", "Quit", "Opacity", "Start with Windows",
            "Open Sound settings", "Stream", "Start at login", "No active audio device");
        Check.Equal("Could not open Sound settings.", Loc.T("SoundSettingsFailed"));
        Check.Equal("Could not change the audio device.", Loc.T("DeviceChangeFailed"));
    }

    private static void CheckMenuText(string language, string automatic, string quit, string opacity,
        string startWithWindows, string soundSettings, string stream, string startAtLogin, string noActiveDevice)
    {
        Check.Equal(language, Loc.T("Language"));
        Check.Equal(automatic, Loc.T("Automatic"));
        Check.Equal("English", Loc.T("English"));
        Check.Equal("Français", Loc.T("French"));
        Check.Equal(quit, Loc.T("Quit"));
        Check.Equal(opacity, Loc.T("Opacity"));
        Check.Equal(startWithWindows, Loc.T("StartWithWindows"));
        Check.Equal(soundSettings, Loc.T("OpenSoundSettings"));
        Check.Equal(stream, Loc.T("Stream"));
        Check.Equal(startAtLogin, Loc.T("StartAtLogin"));
        Check.Equal(noActiveDevice, Loc.T("NoActiveDevice"));
    }

    private static void CheckLocalizedView(string language, string output, string input, string none,
        string callsPrefix, string processFallback)
    {
        Loc.Setting = language;
        Check.Equal(language, Loc.CurrentLanguage);
        CheckDeviceRows(output, input, callsPrefix);
        CheckEmptySnapshot(none);
        CheckAppNames(processFallback);
    }

    private static void CheckChangingLanguage()
    {
        Loc.Setting = "fr";
        var snapshot = new Snapshot();
        snapshot.Usages.Add(new Usage
        {
            ProcessId = 42,
            AppName = AppNames.Resolve(42, pid => null, includeFallback: false)
        });

        var french = ViewBuilder.Build(snapshot);
        Check.Equal("● Processus 42", french[0].Apps[0].Text);

        Loc.Setting = "en";
        var english = ViewBuilder.Build(snapshot);
        Check.Equal("● Process 42", english[0].Apps[0].Text);
        Check.Equal(false, ViewBuilder.SameView(french, english));
    }

    private static void CheckDeviceRows(string output, string input, string callsPrefix)
    {
        var headphones = new Device { Id = "headphones", Name = "Casque" };
        var handsFree = new Device { Id = "hands-free", Name = "Casque Hands-Free" };
        var usbMicrophone = new Device { Id = "usb-mic", Name = "Micro USB" };
        var builtInMicrophone = new Device { Id = "built-in-mic", Name = "Micro intégré" };

        var snapshot = new Snapshot
        {
            DefaultOutput = headphones,
            CommOutput = handsFree,
            DefaultInput = usbMicrophone,
            CommInput = usbMicrophone,
            Usages = new List<Usage>
            {
                new Usage { IsInput = false, ProcessId = 10, AppName = "Teams", Device = headphones },
                new Usage { IsInput = true, ProcessId = 20, AppName = "WhatsApp", Device = builtInMicrophone }
            }
        };

        var view = ViewBuilder.Build(snapshot);
        Check.Equal(output, view[0].Title);
        Check.Equal(input, view[1].Title);
        Check.Equal(callsPrefix + handsFree.Name, view[0].Comm.Text);
        Check.Equal(true, view[0].Comm.Warning);
        Check.Equal(null, view[1].Comm); // réglages identiques : ligne masquée
        Check.Equal("● Teams", view[0].Apps[0].Text);
        Check.Equal(false, view[0].Apps[0].Warning);
        Check.Equal("● WhatsApp → " + builtInMicrophone.Name, view[1].Apps[0].Text);
        Check.Equal(true, view[1].Apps[0].Warning);

        var communicationSnapshot = new Snapshot
        {
            DefaultOutput = headphones,
            CommOutput = handsFree,
            Usages = new List<Usage>
            {
                new Usage { IsInput = false, ProcessId = 10, AppName = "Teams", Device = handsFree }
            }
        };

        Row row = ViewBuilder.Build(communicationSnapshot)[0].Apps[0];
        Check.Equal("● Teams → " + handsFree.Name, row.Text);
        Check.Equal(false, row.Warning);

        snapshot.Usages.Add(new Usage
        {
            IsInput = false,
            ProcessId = 11,
            AppName = "Teams",
            Device = new Device { Id = headphones.Id, Name = headphones.Name }
        });
        Check.Equal(1, ViewBuilder.Build(snapshot)[0].Apps.Count);
    }

    private static void CheckEmptySnapshot(string none)
    {
        var empty = ViewBuilder.Build(new Snapshot { Usages = new List<Usage>() });
        Check.Equal(none, empty[0].DeviceName);
        Check.Equal(none, empty[1].DeviceName);
        Check.Equal(null, empty[1].Comm);
    }

    private static void CheckAppNames(string processFallback)
    {
        Check.Equal("Teams", AppNames.Resolve(1, Fake("ms-teams")));
        Check.Equal("WhatsApp", AppNames.Resolve(1, Fake("WhatsApp.Root")));
        Check.Equal("WhatsApp", AppNames.Resolve(3, Chain("msedgewebview2", "msedgewebview2", "WhatsApp.Root")));
        Check.Equal(processFallback, AppNames.Resolve(42, pid => null));
        Check.Equal("WebView2", AppNames.Resolve(5, SelfParent("msedgewebview2")));
        Check.Equal("Brave", AppNames.Resolve(1, Fake("brave")));
        Check.Equal("vlc", AppNames.Resolve(1, Fake("vlc")));
    }

    private static void CheckPlacement()
    {
        var window = new Size(340, 200);
        var primary = new Rectangle(0, 0, 1920, 1040);
        var secondary = new Rectangle(-1280, 0, 1280, 1000);
        var fallback = new Point(1568, 12);

        Check.Equal(fallback, Placement.Choose(null, window, new[] { primary }, primary));
        Check.Equal(new Point(100, 100), Placement.Choose(new Point(100, 100), window, new[] { primary }, primary));
        Check.Equal(fallback, Placement.Choose(new Point(3000, 100), window, new[] { primary }, primary));
        Check.Equal(new Point(-1200, 100),
            Placement.Choose(new Point(-1200, 100), window, new[] { primary, secondary }, primary));
        Check.Equal(fallback, Placement.Choose(new Point(1800, 100), window, new[] { primary }, primary));
        Check.Equal(fallback, Placement.Choose(new Point(int.MaxValue, 100), window, new[] { primary }, primary));

        // Écran retiré : la position est oubliée ; à cheval sur un bord : elle est gardée.
        Check.Equal((Point?)null, Placement.OnScreen(new Point(3000, 100), window, new[] { primary }));
        Check.Equal((Point?)new Point(1800, 100), Placement.OnScreen(new Point(1800, 100), window, new[] { primary }));

        var smallScreen = new Rectangle(-300, 20, 300, 150);
        Check.Equal(smallScreen.Location, Placement.Choose(null, window, new[] { smallScreen }, smallScreen));
    }

    private static void CheckCloseButtonPlacement()
    {
        var areas = new[]
        {
            new Rectangle(-1920, 911, 1920, 1040),
            new Rectangle(0, 0, 1920, 1040),
            new Rectangle(1920, 0, 1920, 1040)
        };
        var window = new Size(340, 200);
        var closeButton = new Rectangle(309, 8, 25, 22);

        Check.Equal(new Point(-340, 1136),
            Placement.KeepCloseButtonVisible(new Point(-70, 1136), window, closeButton, areas));
        Check.Equal(new Point(1700, 100),
            Placement.KeepCloseButtonVisible(new Point(1700, 100), window, closeButton, areas));
        Check.Equal(new Point(1580, 100),
            Placement.KeepCloseButtonVisible(new Point(1595, 100), window, closeButton, areas));
        Check.Equal(new Point(3506, 1010),
            Placement.KeepCloseButtonVisible(new Point(3506, 1010), window, closeButton, areas));
        Check.Equal(new Point(3500, 100),
            Placement.KeepCloseButtonVisible(new Point(3507, 100), window, closeButton, areas));
        Check.Equal(new Point(-2200, 1000),
            Placement.KeepCloseButtonVisible(new Point(-2200, 1000), window, closeButton, areas));
        Check.Equal(new Point(3500, 0),
            Placement.KeepCloseButtonVisible(new Point(4000, -30), window, closeButton, areas));
        Check.Equal(new Point(3500, 100),
            Placement.KeepCloseButtonVisible(new Point(int.MaxValue, 100), window, closeButton, areas));
        Check.Equal(new Point(-1000, 1921),
            Placement.KeepCloseButtonVisible(new Point(-1000, 1940), new Size(340, 1200), closeButton, areas));
    }

    private static void CheckDeviceLists()
    {
        var headphones = new Device { Id = "headphones", Name = "Casque" };
        var spare = new Device { Id = "spare", Name = "Casque" };
        var microphone = new Device { Id = "microphone", Name = "Micro" };
        var snapshot = new Snapshot
        {
            DefaultOutput = headphones,
            CommOutput = headphones,
            DefaultInput = microphone,
            CommInput = microphone,
            Outputs = new List<Device> { headphones, spare },
            Inputs = new List<Device> { microphone }
        };

        var view = ViewBuilder.Build(snapshot);
        Check.Equal(false, view[0].IsInput);
        Check.Equal(headphones.Id, view[0].DefaultId);
        Check.Equal(2, view[0].Devices.Count);
        Check.Equal(headphones, view[0].Devices[0]);
        Check.Equal(spare, view[0].Devices[1]);
        Check.Equal(true, view[1].IsInput);
        Check.Equal(microphone.Id, view[1].DefaultId);
        Check.Equal(microphone, view[1].Devices[0]);

        var empty = ViewBuilder.Build(new Snapshot());
        Check.Equal(null, empty[0].DefaultId);
        Check.Equal(0, empty[0].Devices.Count);
        Check.Equal(null, empty[1].DefaultId);
        Check.Equal(0, empty[1].Devices.Count);

        snapshot.Outputs = new List<Device>
        {
            new Device { Id = headphones.Id, Name = headphones.Name },
            new Device { Id = spare.Id, Name = spare.Name }
        };
        Check.Equal(true, ViewBuilder.SameView(view, ViewBuilder.Build(snapshot)));

        snapshot.Outputs[1] = new Device { Id = "replacement", Name = spare.Name };
        Check.Equal(false, ViewBuilder.SameView(view, ViewBuilder.Build(snapshot)));

        snapshot.Outputs[1] = new Device { Id = spare.Id, Name = "Enceintes" };
        Check.Equal(false, ViewBuilder.SameView(view, ViewBuilder.Build(snapshot)));

        snapshot.Outputs.RemoveAt(1);
        Check.Equal(false, ViewBuilder.SameView(view, ViewBuilder.Build(snapshot)));

        snapshot.Outputs = new List<Device> { headphones, spare };
        snapshot.DefaultOutput = spare;
        snapshot.CommOutput = spare;
        Check.Equal(false, ViewBuilder.SameView(view, ViewBuilder.Build(snapshot)));
    }

    private static void CheckDeviceSwitching()
    {
        var calls = new List<string>();
        Func<string, int, int> record = (id, role) =>
        {
            calls.Add(id + "/" + role);
            return 1; // A nonnegative HRESULT is success.
        };

        Check.Equal(true, DeviceSwitcher.SetDefault("headphones", record));
        Check.Equal("headphones/0,headphones/1,headphones/2", string.Join(",", calls));

        calls.Clear();
        Check.Equal(false, DeviceSwitcher.SetDefault("headphones", (id, role) =>
        {
            record(id, role);
            return role == 1 ? unchecked((int)0x80004005) : 0;
        }));
        Check.Equal("headphones/0,headphones/1,headphones/2", string.Join(",", calls));

        calls.Clear();
        Check.Equal(false, DeviceSwitcher.SetDefault("headphones", (id, role) =>
        {
            record(id, role);
            if (role == 0)
                throw new InvalidOperationException();
            return 0;
        }));
        Check.Equal("headphones/0,headphones/1,headphones/2", string.Join(",", calls));

        calls.Clear();
        Check.Equal(false, DeviceSwitcher.SetDefault("", record));
        Check.Equal(false, DeviceSwitcher.SetDefault(null, record));
        Check.Equal(0, calls.Count);
    }

    private static void CheckPolicyConfigSlots()
    {
        var flags = System.Reflection.BindingFlags.NonPublic;
        Type coclass = typeof(PolicyConfig).GetNestedType("PolicyConfigClient", flags);
        Type contract = typeof(PolicyConfig).GetNestedType("IPolicyConfig", flags);
        Check.Equal(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"), coclass.GUID);
        Check.Equal(new Guid("f8679f50-850a-41cf-9c72-430f290290c8"), contract.GUID);
        var methods = contract.GetMethods();
        Array.Sort(methods, (first, second) => first.MetadataToken.CompareTo(second.MetadataToken));
        string[] names = Array.ConvertAll(methods, method => method.Name);
        Check.Equal("GetMixFormat,GetDeviceFormat,ResetDeviceFormat,SetDeviceFormat,GetProcessingPeriod," +
            "SetProcessingPeriod,GetShareMode,SetShareMode,GetPropertyValue,SetPropertyValue," +
            "SetDefaultEndpoint,SetEndpointVisibility", string.Join(",", names));
    }

    private static void CheckOpacity()
    {
        Check.Equal(100, Opacity.Parse("100"));
        Check.Equal(80, Opacity.Parse("80"));
        Check.Equal(65, Opacity.Parse("65"));
        Check.Equal(50, Opacity.Parse("50"));
        Check.Equal(80, Opacity.Parse("37"));
        Check.Equal(80, Opacity.Parse(""));
        Check.Equal(80, Opacity.Parse(null));
    }

    private static Func<int, ProcInfo> Fake(string name)
    {
        return pid => pid == 1 ? new ProcInfo { Name = name, ParentId = 0 } : null;
    }

    private static Func<int, ProcInfo> Chain(params string[] names)
    {
        return pid =>
        {
            if (pid < 1 || pid > names.Length)
                return null;

            return new ProcInfo { Name = names[names.Length - pid], ParentId = pid - 1 };
        };
    }

    private static Func<int, ProcInfo> SelfParent(string name)
    {
        return pid => new ProcInfo { Name = name, ParentId = pid };
    }
}

internal static class Check
{
    internal static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException(string.Format("Attendu « {0} », obtenu « {1} ».", expected, actual));
    }
}

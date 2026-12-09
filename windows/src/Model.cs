using System;
using System.Collections.Generic;

internal sealed class Device
{
    public string Id;
    public string Name;
}

internal sealed class Usage
{
    public bool IsInput;
    public int ProcessId;
    public Device Device;

    private string appName;

    public string AppName
    {
        get { return appName ?? AppNames.ProcessFallback(ProcessId); }
        set { appName = value; }
    }
}

internal sealed class Snapshot
{
    public Device DefaultOutput;
    public Device CommOutput;
    public Device DefaultInput;
    public Device CommInput;
    public List<Device> Outputs = new List<Device>();
    public List<Device> Inputs = new List<Device>();
    public List<Usage> Usages = new List<Usage>();
}

internal sealed class Row
{
    public string Text;
    public bool Warning;
}

internal sealed class Section
{
    public string Title;
    public string DeviceName;
    public bool IsInput;
    public List<Device> Devices;
    public string DefaultId;
    public Row Comm;
    public List<Row> Apps;
}

internal sealed class ProcInfo
{
    public string Name;
    public int ParentId;
}

internal static class ViewBuilder
{
    public static List<Section> Build(Snapshot snapshot)
    {
        return new List<Section>
        {
            BuildSection(Loc.T("Output"), false, snapshot.DefaultOutput, snapshot.CommOutput, snapshot.Outputs, snapshot.Usages),
            BuildSection(Loc.T("Input"), true, snapshot.DefaultInput, snapshot.CommInput, snapshot.Inputs, snapshot.Usages)
        };
    }

    public static bool SameView(List<Section> before, List<Section> after)
    {
        if (before.Count != after.Count)
            return false;

        for (int i = 0; i < before.Count; i++)
        {
            Section first = before[i];
            Section second = after[i];
            if (first.Title != second.Title || first.IsInput != second.IsInput ||
                first.DeviceName != second.DeviceName || first.DefaultId != second.DefaultId ||
                !SameRow(first.Comm, second.Comm) || first.Apps.Count != second.Apps.Count ||
                first.Devices.Count != second.Devices.Count)
                return false;

            for (int j = 0; j < first.Apps.Count; j++)
            {
                if (!SameRow(first.Apps[j], second.Apps[j]))
                    return false;
            }

            for (int j = 0; j < first.Devices.Count; j++)
            {
                if (!SameDevice(first.Devices[j], second.Devices[j]) || first.Devices[j].Name != second.Devices[j].Name)
                    return false;
            }
        }

        return true;
    }

    private static bool SameRow(Row first, Row second)
    {
        if (first == null || second == null)
            return first == second;

        return first.Text == second.Text && first.Warning == second.Warning;
    }

    private static Section BuildSection(string title, bool isInput, Device defaultDevice,
        Device commDevice, List<Device> devices, List<Usage> usages)
    {
        var section = new Section
        {
            Title = title,
            DeviceName = GetDeviceName(defaultDevice),
            IsInput = isInput,
            Devices = devices == null ? new List<Device>() : new List<Device>(devices),
            DefaultId = defaultDevice == null ? null : defaultDevice.Id,
            // Shown only when the calls setting differs from the default.
            Comm = SameDevice(defaultDevice, commDevice) ? null : new Row
            {
                Text = Loc.T("Calls", GetDeviceName(commDevice)),
                Warning = true
            },
            Apps = new List<Row>()
        };

        if (usages == null)
            return section;

        var seen = new HashSet<Tuple<string, string>>();
        foreach (Usage usage in usages)
        {
            if (usage.IsInput != isInput)
                continue;

            string deviceId = usage.Device == null ? null : usage.Device.Id;
            string appName = usage.AppName;
            if (!seen.Add(Tuple.Create(appName, deviceId)))
                continue;

            bool onDefault = SameDevice(usage.Device, defaultDevice);
            section.Apps.Add(new Row
            {
                Text = onDefault ? Loc.T("AppRow", appName) : Loc.T("AppOnDevice", appName, GetDeviceName(usage.Device)),
                Warning = !onDefault && !SameDevice(usage.Device, commDevice)
            });
        }

        return section;
    }

    private static string GetDeviceName(Device device)
    {
        return device == null ? Loc.T("None") : device.Name;
    }

    private static bool SameDevice(Device first, Device second)
    {
        if (first == null || second == null)
            return first == second;

        return string.Equals(first.Id, second.Id, StringComparison.Ordinal);
    }
}

internal static class AppNames
{
    public static string Resolve(int pid, Func<int, ProcInfo> lookup, bool includeFallback = true)
    {
        ProcInfo process = lookup(pid);
        if (process == null || string.IsNullOrEmpty(process.Name))
            return includeFallback ? ProcessFallback(pid) : null;

        if (!IsWebView2(process.Name))
            return DisplayName(process.Name);

        var visited = new HashSet<int> { pid };
        for (int depth = 0; depth < 10; depth++)
        {
            int parentId = process.ParentId;
            if (parentId <= 0 || !visited.Add(parentId))
                break;

            process = lookup(parentId);
            if (process == null || string.IsNullOrEmpty(process.Name))
                break;

            if (!IsWebView2(process.Name))
                return DisplayName(process.Name);
        }

        return Loc.T("WebView2");
    }

    public static string ProcessFallback(int pid)
    {
        return Loc.T("Process", pid);
    }

    private static bool IsWebView2(string name)
    {
        return string.Equals(name, "msedgewebview2", StringComparison.OrdinalIgnoreCase);
    }

    private static string DisplayName(string name)
    {
        switch (name.ToLowerInvariant())
        {
            case "ms-teams":
            case "teams":
                return Loc.T("Teams");
            case "whatsapp":
            case "whatsapp.root":
                return Loc.T("WhatsApp");
            case "chrome":
                return Loc.T("Chrome");
            case "msedge":
                return Loc.T("Edge");
            case "brave":
                return Loc.T("Brave");
            default:
                return name;
        }
    }
}

internal static class SoundPanel
{
    // No quotes: control.exe receives them literally and opens nothing.
    public const string Arguments = "mmsys.cpl,,1";
}

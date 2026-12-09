using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

internal static class AudioReader
{
    private const uint DeviceStateActive = 1;
    private const uint ClsctxAll = 0x17;
    private const uint StgmRead = 0;
    private const int AudioSessionStateActive = 1;
    private const int S_OK = 0;
    private const ushort VtLpwstr = 31;
    private const uint Th32csSnapProcess = 2;
    private const int MaxPath = 260;

    private static readonly PropertyKey FriendlyNameKey = new PropertyKey
    {
        FormatId = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
        PropertyId = 14
    };

    public static Snapshot Read()
    {
        var snapshot = new Snapshot();
        object nativeEnumerator = new MMDeviceEnumerator();
        try
        {
            var enumerator = (IMMDeviceEnumerator)nativeEnumerator;
            snapshot.DefaultOutput = ReadDefault(enumerator, DataFlow.Render, Role.Console);
            snapshot.CommOutput = ReadDefault(enumerator, DataFlow.Render, Role.Communications);
            snapshot.DefaultInput = ReadDefault(enumerator, DataFlow.Capture, Role.Console);
            snapshot.CommInput = ReadDefault(enumerator, DataFlow.Capture, Role.Communications);
            ReadEndpoints(enumerator, DataFlow.Render, snapshot.Outputs, snapshot.Usages);
            ReadEndpoints(enumerator, DataFlow.Capture, snapshot.Inputs, snapshot.Usages);
        }
        finally
        {
            ReleaseComObject(nativeEnumerator);
        }

        if (snapshot.Usages.Count > 0)
        {
            Dictionary<int, ProcInfo> processes = ReadProcesses();
            Func<int, ProcInfo> lookup = pid =>
            {
                ProcInfo info;
                return processes.TryGetValue(pid, out info) ? info : null;
            };
            // Resolve missing names when displaying the snapshot, using the current language.
            foreach (Usage usage in snapshot.Usages)
                usage.AppName = AppNames.Resolve(usage.ProcessId, lookup, includeFallback: false);
        }

        return snapshot;
    }

    public static Device[] ReadDefaultsByRole(bool isInput)
    {
        object nativeEnumerator = new MMDeviceEnumerator();
        try
        {
            var enumerator = (IMMDeviceEnumerator)nativeEnumerator;
            DataFlow flow = isInput ? DataFlow.Capture : DataFlow.Render;
            return new[]
            {
                ReadDefault(enumerator, flow, Role.Console),
                ReadDefault(enumerator, flow, Role.Multimedia),
                ReadDefault(enumerator, flow, Role.Communications)
            };
        }
        finally
        {
            ReleaseComObject(nativeEnumerator);
        }
    }

    private static Device ReadDefault(IMMDeviceEnumerator enumerator, DataFlow flow, Role role)
    {
        IMMDevice endpoint = null;
        try
        {
            CheckHResult(enumerator.GetDefaultAudioEndpoint(flow, role, out endpoint));
            return ReadDevice(endpoint);
        }
        catch (COMException)
        {
            // The role may have no default, or the endpoint may have disappeared.
            return null;
        }
        finally
        {
            ReleaseComObject(endpoint);
        }
    }

    private static Device ReadDevice(IMMDevice endpoint)
    {
        IntPtr nativeId = IntPtr.Zero;
        IPropertyStore properties = null;
        var value = new PropVariant();
        try
        {
            CheckHResult(endpoint.GetId(out nativeId));
            string id = Marshal.PtrToStringUni(nativeId);
            CheckHResult(endpoint.OpenPropertyStore(StgmRead, out properties));
            PropertyKey key = FriendlyNameKey;
            CheckHResult(properties.GetValue(ref key, out value));
            string name = value.Type == VtLpwstr ? Marshal.PtrToStringUni(value.StringValue) : null;
            return new Device { Id = id, Name = string.IsNullOrEmpty(name) ? id : name };
        }
        finally
        {
            PropVariantClear(ref value);
            ReleaseComObject(properties);
            Marshal.FreeCoTaskMem(nativeId);
        }
    }

    private static void ReadEndpoints(IMMDeviceEnumerator enumerator, DataFlow flow, List<Device> devices,
        List<Usage> usages)
    {
        IMMDeviceCollection endpoints = null;
        try
        {
            CheckHResult(enumerator.EnumAudioEndpoints(flow, DeviceStateActive, out endpoints));
            uint count;
            CheckHResult(endpoints.GetCount(out count));
            for (uint index = 0; index < count; index++)
            {
                IMMDevice endpoint = null;
                try
                {
                    CheckHResult(endpoints.Item(index, out endpoint));
                    Device device = ReadDevice(endpoint);
                    devices.Add(device);
                    ReadEndpointUsages(endpoint, device, flow == DataFlow.Capture, usages);
                }
                catch (COMException)
                {
                    // An endpoint can disappear while the collection is being read.
                }
                finally
                {
                    ReleaseComObject(endpoint);
                }
            }
        }
        finally
        {
            ReleaseComObject(endpoints);
        }

        devices.Sort((first, second) =>
        {
            int byName = StringComparer.CurrentCultureIgnoreCase.Compare(first.Name, second.Name);
            return byName != 0 ? byName : StringComparer.Ordinal.Compare(first.Id, second.Id);
        });
    }

    private static void ReadEndpointUsages(IMMDevice endpoint, Device device, bool isInput, List<Usage> usages)
    {
        object managerObject = null;
        IAudioSessionEnumerator sessions = null;
        try
        {
            Guid managerId = typeof(IAudioSessionManager2).GUID;
            CheckHResult(endpoint.Activate(ref managerId, ClsctxAll, IntPtr.Zero, out managerObject));
            var manager = (IAudioSessionManager2)managerObject;
            CheckHResult(manager.GetSessionEnumerator(out sessions));
            int count;
            CheckHResult(sessions.GetCount(out count));

            for (int index = 0; index < count; index++)
            {
                object sessionObject = null;
                try
                {
                    CheckHResult(sessions.GetSession(index, out sessionObject));
                    var session = sessionObject as IAudioSessionControl2;
                    if (session == null)
                        continue;

                    int state;
                    CheckHResult(session.GetState(out state));
                    if (state != AudioSessionStateActive)
                        continue;

                    int systemSounds = session.IsSystemSoundsSession();
                    CheckHResult(systemSounds);
                    if (systemSounds == S_OK)
                        continue;

                    int pid;
                    // AUDCLNT_S_NO_SINGLE_PROCESS still returns the creating process's PID.
                    CheckHResult(session.GetProcessId(out pid));
                    if (pid != 0)
                        usages.Add(new Usage { IsInput = isInput, ProcessId = pid, Device = device });
                }
                catch (COMException)
                {
                    // Sessions can close or disconnect during enumeration.
                }
                finally
                {
                    ReleaseComObject(sessionObject);
                }
            }
        }
        finally
        {
            ReleaseComObject(sessions);
            ReleaseComObject(managerObject);
        }
    }

    private static Dictionary<int, ProcInfo> ReadProcesses()
    {
        var processes = new Dictionary<int, ProcInfo>();
        IntPtr handle = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (handle == new IntPtr(-1))
            return processes;

        try
        {
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
            if (Process32First(handle, ref entry))
            {
                do
                {
                    processes[entry.ProcessId] = new ProcInfo
                    {
                        Name = Path.GetFileNameWithoutExtension(entry.ExeFile),
                        ParentId = entry.ParentProcessId
                    };
                } while (Process32Next(handle, ref entry));
            }
        }
        finally
        {
            CloseHandle(handle);
        }

        return processes;
    }

    private static void CheckHResult(int result)
    {
        if (result < 0)
            throw new COMException(string.Format("Core Audio HRESULT 0x{0:X8}", result), result);
    }

    private static void ReleaseComObject(object instance)
    {
        if (instance != null)
            Marshal.ReleaseComObject(instance);
    }

    private enum DataFlow { Render = 0, Capture = 1 }
    private enum Role { Console = 0, Multimedia = 1, Communications = 2 }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid FormatId;
        public uint PropertyId;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr StringValue;
        // The counted-array member reserves the full union on both x86 and x64.
        [FieldOffset(8)] private CountedArray array;

        [StructLayout(LayoutKind.Sequential)]
        private struct CountedArray
        {
            public uint Count;
            public IntPtr Elements;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size;
        public uint Usage;
        public int ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public int ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxPath)] public string ExeFile;
    }

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int PropVariantClear(ref PropVariant value);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private sealed class MMDeviceEnumerator { }

    // The declarations below follow the SDK vtables after the three IUnknown slots.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(DataFlow flow, uint stateMask, out IMMDeviceCollection endpoints);
        [PreserveSig] int GetDefaultAudioEndpoint(DataFlow flow, Role role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice endpoint);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice endpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate([In] ref Guid iid, uint context, IntPtr parameters,
            [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(uint access, out IPropertyStore properties);
        [PreserveSig] int GetId(out IntPtr id);
        [PreserveSig] int GetState(out uint state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue([In] ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetValue([In] ref PropertyKey key, [In] ref PropVariant value);
        [PreserveSig] int Commit();
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        // IAudioSessionManager slots precede the extended interface's methods.
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, uint streamFlags, out IntPtr control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, uint streamFlags, out IntPtr volume);

        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
        [PreserveSig] int RegisterSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr notification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notification);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        // IAudioSessionControl slots precede the extended interface's methods.
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out IntPtr name);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr eventContext);
        [PreserveSig] int GetIconPath(out IntPtr path);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr eventContext);
        [PreserveSig] int GetGroupingParam(out Guid groupingId);
        [PreserveSig] int SetGroupingParam([In] ref Guid groupingId, IntPtr eventContext);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr events);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr events);

        [PreserveSig] int GetSessionIdentifier(out IntPtr id);
        [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr id);
        [PreserveSig] int GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }
}

using System;
using System.Runtime.InteropServices;

internal static class DeviceSwitcher
{
    public static bool SetDefault(string deviceId, Func<string, int, int> setRole)
    {
        if (string.IsNullOrEmpty(deviceId))
            return false;

        bool success = true;
        for (int role = 0; role < 3; role++)
        {
            try
            {
                if (setRole(deviceId, role) < 0)
                    success = false;
            }
            catch (Exception)
            {
                success = false;
            }
        }

        return success;
    }
}

internal static class PolicyConfig
{
    public static bool SetDefault(string deviceId)
    {
        return !string.IsNullOrEmpty(deviceId) &&
            WithPolicyConfig(config => DeviceSwitcher.SetDefault(deviceId, config.SetDefaultEndpoint));
    }

    public static bool SetDefaultForRole(string deviceId, int role)
    {
        return !string.IsNullOrEmpty(deviceId) &&
            WithPolicyConfig(config => config.SetDefaultEndpoint(deviceId, role) >= 0);
    }

    private static bool WithPolicyConfig(Func<IPolicyConfig, bool> action)
    {
        object client = null;
        try
        {
            client = new PolicyConfigClient();
            return action((IPolicyConfig)client);
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (client != null)
                Marshal.ReleaseComObject(client);
        }
    }

    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
    private sealed class PolicyConfigClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        // Keep every preceding slot, including ResetDeviceFormat.
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr format);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int defaultFormat,
            out IntPtr format);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr endpointFormat,
            IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, int defaultPeriod,
            IntPtr period, IntPtr minimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr period);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
    }
}

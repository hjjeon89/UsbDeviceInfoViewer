using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace UsbDeviceInfoViewer;

public class UsbDeviceInfo
{
    public string Description { get; set; } = "";
    public string InstanceId { get; set; } = "";
    public string DevicePath { get; set; } = "";
    public Dictionary<string, string> Properties { get; set; } = new();

    public string DeviceId => ExtractDeviceId(InstanceId);

    private static string ExtractDeviceId(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId)) return "";
        int lastBackslash = instanceId.LastIndexOf('\\');
        return lastBackslash >= 0 ? instanceId[(lastBackslash + 1)..] : instanceId;
    }

    public override string ToString()
    {
        string friendly = Properties.GetValueOrDefault("Friendly Name", "") ?? "";
        if (!string.IsNullOrEmpty(friendly)) return friendly;
        if (!string.IsNullOrEmpty(Description)) return Description;
        return InstanceId;
    }
}

public static class SetupApi
{
    // GUID_DEVINTERFACE_USB_DEVICE
    private static readonly Guid GUID_DEVINTERFACE_USB_DEVICE =
        new("A5DCBF10-6530-11D2-901F-00C04FB951ED");

    // Candlelight device interface GUID
    private static readonly Guid GUID_DEVINTERFACE_CANDLELIGHT =
        new("c15b4308-04d3-11e6-b3ea-6057189e6443");

    private const int DIGCF_PRESENT = 0x02;
    private const int DIGCF_DEVICEINTERFACE = 0x10;

    // SPDRP constants
    private const uint SPDRP_DEVICEDESC = 0;
    private const uint SPDRP_HARDWAREID = 1;
    private const uint SPDRP_COMPATIBLEIDS = 2;
    private const uint SPDRP_SERVICE = 4;
    private const uint SPDRP_CLASS = 7;
    private const uint SPDRP_CLASSGUID = 8;
    private const uint SPDRP_DRIVER = 9;
    private const uint SPDRP_MFG = 11;
    private const uint SPDRP_FRIENDLYNAME = 12;
    private const uint SPDRP_LOCATION_INFORMATION = 13;
    private const uint SPDRP_PHYSICAL_DEVICE_OBJECT_NAME = 14;
    private const uint SPDRP_ENUMERATOR_NAME = 22;

    public static readonly Dictionary<string, uint> PropertyMap = new()
    {
        { "Description", SPDRP_DEVICEDESC },
        { "Friendly Name", SPDRP_FRIENDLYNAME },
        { "Manufacturer", SPDRP_MFG },
        { "Hardware IDs", SPDRP_HARDWAREID },
        { "Compatible IDs", SPDRP_COMPATIBLEIDS },
        { "Location", SPDRP_LOCATION_INFORMATION },
        { "Service", SPDRP_SERVICE },
        { "Class", SPDRP_CLASS },
        { "Class GUID", SPDRP_CLASSGUID },
        { "Driver", SPDRP_DRIVER },
        { "Enumerator Name", SPDRP_ENUMERATOR_NAME },
        { "Physical Device Object Name", SPDRP_PHYSICAL_DEVICE_OBJECT_NAME },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(
        ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet, IntPtr deviceInfoData,
        ref Guid interfaceClassGuid, uint memberIndex,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetailW(
        IntPtr deviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData,
        IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize,
        out uint requiredSize, ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(
        IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
        uint property, out uint propertyRegDataType,
        IntPtr propertyBuffer, uint propertyBufferSize, out uint requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(
        IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
        StringBuilder deviceInstanceId, uint deviceInstanceIdSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    private static string GetDeviceRegistryProperty(
        IntPtr deviceInfoSet, ref SP_DEVINFO_DATA devInfoData, uint property)
    {
        SetupDiGetDeviceRegistryPropertyW(deviceInfoSet, ref devInfoData, property,
            out _, IntPtr.Zero, 0, out uint requiredSize);

        if (requiredSize == 0) return "";

        IntPtr buffer = Marshal.AllocHGlobal((int)requiredSize);
        try
        {
            if (SetupDiGetDeviceRegistryPropertyW(deviceInfoSet, ref devInfoData, property,
                out uint regDataType, buffer, requiredSize, out _))
            {
                // REG_MULTI_SZ (type 7) - multiple null-terminated strings
                if (regDataType == 7)
                {
                    var result = new List<string>();
                    int offset = 0;
                    while (offset < (int)requiredSize - 2)
                    {
                        string s = Marshal.PtrToStringUni(buffer + offset) ?? "";
                        if (s.Length == 0) break;
                        result.Add(s);
                        offset += (s.Length + 1) * 2;
                    }
                    return string.Join("\n", result);
                }
                return Marshal.PtrToStringUni(buffer) ?? "";
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return "";
    }

    private static readonly Guid[] DeviceGuids =
    {
        GUID_DEVINTERFACE_USB_DEVICE,
        GUID_DEVINTERFACE_CANDLELIGHT,
    };

    public static List<UsbDeviceInfo> EnumerateUsbDevices()
    {
        var devices = new List<UsbDeviceInfo>();
        var seenInstanceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var deviceGuid in DeviceGuids)
        {
            EnumerateByGuid(deviceGuid, devices, seenInstanceIds);
        }

        return devices;
    }

    private static void EnumerateByGuid(
        Guid guid, List<UsbDeviceInfo> devices, HashSet<string> seenInstanceIds)
    {
        IntPtr deviceInfoSet = SetupDiGetClassDevsW(ref guid, IntPtr.Zero, IntPtr.Zero,
            DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);

        if (deviceInfoSet == new IntPtr(-1))
            return;

        try
        {
            uint memberIndex = 0;
            while (true)
            {
                var interfaceData = new SP_DEVICE_INTERFACE_DATA();
                interfaceData.cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>();

                if (!SetupDiEnumDeviceInterfaces(deviceInfoSet, IntPtr.Zero,
                    ref guid, memberIndex, ref interfaceData))
                    break;

                var devInfoData = new SP_DEVINFO_DATA();
                devInfoData.cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>();

                // First call to get required size
                SetupDiGetDeviceInterfaceDetailW(deviceInfoSet, ref interfaceData,
                    IntPtr.Zero, 0, out uint requiredSize, ref devInfoData);

                string devicePath = "";
                if (requiredSize > 0)
                {
                    IntPtr detailBuffer = Marshal.AllocHGlobal((int)requiredSize);
                    try
                    {
                        // cbSize: 8 on x64, 6 on x86
                        Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);

                        devInfoData = new SP_DEVINFO_DATA();
                        devInfoData.cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>();

                        if (SetupDiGetDeviceInterfaceDetailW(deviceInfoSet, ref interfaceData,
                            detailBuffer, requiredSize, out _, ref devInfoData))
                        {
                            devicePath = Marshal.PtrToStringUni(detailBuffer + 4) ?? "";
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuffer);
                    }
                }

                // Get Instance ID
                var sbInstanceId = new StringBuilder(256);
                SetupDiGetDeviceInstanceIdW(deviceInfoSet, ref devInfoData,
                    sbInstanceId, (uint)sbInstanceId.Capacity, out _);
                string instanceId = sbInstanceId.ToString();

                // Get Description
                string description = GetDeviceRegistryProperty(
                    deviceInfoSet, ref devInfoData, SPDRP_DEVICEDESC);

                // Build device info
                var device = new UsbDeviceInfo
                {
                    Description = description,
                    InstanceId = instanceId,
                    DevicePath = devicePath,
                };

                // Load all properties
                foreach (var kvp in PropertyMap)
                {
                    string value = GetDeviceRegistryProperty(
                        deviceInfoSet, ref devInfoData, kvp.Value);
                    device.Properties[kvp.Key] = value;
                }

                // Add Instance ID and Device Path as queryable properties
                device.Properties["Instance ID"] = instanceId;
                device.Properties["Device Path"] = devicePath;

                // Skip duplicates (same device found via multiple GUIDs)
                if (!seenInstanceIds.Add(instanceId))
                {
                    memberIndex++;
                    continue;
                }

                devices.Add(device);
                memberIndex++;
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }
}

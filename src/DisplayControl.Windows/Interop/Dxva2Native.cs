using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DisplayControl.Windows.Interop;

internal sealed class PhysicalHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    internal PhysicalHandle(nint value) : base(true) => SetHandle(value);
    protected override bool ReleaseHandle() => Dxva2Native.DestroyPhysicalMonitor(handle);
}

internal static class Dxva2Native
{
    private const string Library = "dxva2.dll";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Physical
    {
        public nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint logical, out uint count);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetPhysicalMonitorsFromHMONITOR(nint logical, uint count, [Out] Physical[] monitors);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool DestroyPhysicalMonitor(nint handle);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetMonitorCapabilities(PhysicalHandle monitor, out uint caps, out uint temperatures);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetMonitorBrightness(PhysicalHandle monitor, out uint min, out uint current, out uint max);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool SetMonitorBrightness(PhysicalHandle monitor, uint value);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetMonitorContrast(PhysicalHandle monitor, out uint min, out uint current, out uint max);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool SetMonitorContrast(PhysicalHandle monitor, uint value);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetMonitorColorTemperature(PhysicalHandle monitor, out uint current);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool SetMonitorColorTemperature(PhysicalHandle monitor, uint value);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool GetVCPFeatureAndVCPFeatureReply(PhysicalHandle monitor, byte code,
        out uint type, out uint current, out uint max);

    [DllImport(Library, SetLastError = true)]
    internal static extern bool SetVCPFeature(PhysicalHandle monitor, byte code, uint value);
}

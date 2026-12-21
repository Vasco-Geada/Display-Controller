using System.Runtime.InteropServices;

namespace DisplayControl.Windows.Interop;

internal static class User32Native
{
    private const string User = "user32.dll";
    internal delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint context);

    [DllImport(User, SetLastError = true)]
    internal static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint context);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct Info
    {
        public int Size;
        public int Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport(User, EntryPoint = "GetMonitorInfoW", ExactSpelling = true, SetLastError = true)]
    internal static extern bool GetMonitorInfo(nint monitor, ref Info info);

    // QueryDisplayConfig without virtual-mode flags. The unions are intentionally opaque.
    [StructLayout(LayoutKind.Sequential)]
    internal struct Luid { public uint Low; public int High; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PathInfo
    {
        public Luid SourceAdapter;
        public uint SourceId, SourceMode, SourceStatus;
        public Luid TargetAdapter;
        public uint TargetId, TargetMode, Output, Rotation, Scaling, Numerator, Denominator,
            Scanline, Available, TargetStatus, Flags;
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    internal struct ModeInfo { public uint Type; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Header
    {
        public uint Type, Size;
        public Luid Adapter;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct SourceName
    {
        public Header Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct TargetName
    {
        public Header Header;
        public uint Flags, Technology;
        public ushort Manufacturer, Product;
        public uint Connector;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Friendly;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DevicePath;
    }

    [DllImport(User)]
    internal static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    [DllImport(User)]
    internal static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] pathData,
        ref uint modes, [Out] ModeInfo[] modeData, nint topology);

    [DllImport(User, EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetSource(ref SourceName source);

    [DllImport(User, EntryPoint = "DisplayConfigGetDeviceInfo")]
    internal static extern int GetTarget(ref TargetName target);
}

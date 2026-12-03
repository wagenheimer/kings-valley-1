using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace KingsValley1.Desktop;

internal static class CartridgePicker
{
    public static string? Select()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Use --rom <cartridge.rom or archive.zip> on this platform.");
        string? result = null;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { if (OperatingSystem.IsWindows()) result = SelectWindows(); }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw failure;
        return result;
    }

    public static void ShowError(string message)
    {
        if (OperatingSystem.IsWindows()) MessageBoxW(IntPtr.Zero, message, "King's Valley I - Cartridge setup", 0x10);
    }

    [SupportedOSPlatform("windows")]
    private static string? SelectWindows()
    {
        const int capacity = 4096;
        string previousDirectory = Environment.CurrentDirectory;
        IntPtr buffer = Marshal.AllocHGlobal(capacity * 2);
        IntPtr filter = Marshal.StringToHGlobalUni("MSX cartridge, expanded disk or ZIP\0*.rom;*.dsk;*.zip\0All files\0*.*\0\0");
        IntPtr title = Marshal.StringToHGlobalUni("King's Valley I - Select your original cartridge or expanded disk (ROM, DSK or ZIP)");
        try
        {
            Marshal.WriteInt16(buffer, 0);
            var dialog = new OpenFileName
            {
                Size = (uint)Marshal.SizeOf<OpenFileName>(), Filter = filter, FilterIndex = 1,
                File = buffer, MaxFile = capacity, Title = title,
                Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000004 | 0x00000008
            };
            if (GetOpenFileNameW(ref dialog)) return Marshal.PtrToStringUni(buffer);
            uint error = CommDlgExtendedError();
            if (error != 0) throw new IOException($"The cartridge selection dialog failed (0x{error:X}).");
            return null;
        }
        finally
        {
            Environment.CurrentDirectory = previousDirectory;
            Marshal.FreeHGlobal(buffer); Marshal.FreeHGlobal(filter); Marshal.FreeHGlobal(title);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public uint Size;
        public IntPtr Owner, Instance, Filter, CustomFilter;
        public uint MaxCustomFilter, FilterIndex;
        public IntPtr File;
        public uint MaxFile;
        public IntPtr FileTitle;
        public uint MaxFileTitle;
        public IntPtr InitialDirectory, Title;
        public uint Flags;
        public ushort FileOffset, ExtensionOffset;
        public IntPtr DefaultExtension, CustomData, Hook, TemplateName, Reserved;
        public uint ReservedValue, FlagsEx;
    }

    [DllImport("comdlg32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileNameW(ref OpenFileName value);
    [DllImport("comdlg32.dll", ExactSpelling = true)]
    private static extern uint CommDlgExtendedError();
    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace KingsValley1.Desktop;

/// <summary>Windows file dialog for choosing the original cartridge, disk image or ZIP.</summary>
/// <remarks>
/// The common dialog hosts Explorer and its shell extensions, which need a single-threaded apartment. The game's
/// main thread is not one, so the dialog runs on its own STA thread. Inside the game it is owned by the game
/// window, so it stays in front, and the game keeps drawing while it is open (<see cref="SelectAsync"/>).
/// </remarks>
internal static class CartridgePicker
{
    /// <summary>Shows the dialog and waits for it. Used by the console-only setup path, which has no window.</summary>
    public static string? Select() => SelectAsync(IntPtr.Zero).GetAwaiter().GetResult();

    /// <summary>
    /// Shows the dialog without blocking the caller. Call it from the game thread right after a click or key
    /// press: the game window is then in front and becomes the dialog's owner.
    /// </summary>
    public static Task<string?> SelectAsync() => SelectAsync(OperatingSystem.IsWindows() ? GameWindow() : IntPtr.Zero);

    private static Task<string?> SelectAsync(IntPtr owner)
    {
        if (!OperatingSystem.IsWindows())
            return Task.FromException<string?>(new PlatformNotSupportedException("Use --rom <cartridge.rom or archive.zip> on this platform."));
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { completion.SetResult(OperatingSystem.IsWindows() ? SelectWindows(owner) : null); }
            catch (Exception error) { completion.SetException(error); }
        }) { IsBackground = true, Name = "CartridgePicker" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    /// <summary>The game's own window when it is in front (the player just clicked it), else none.</summary>
    private static IntPtr GameWindow()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero) return IntPtr.Zero;
        GetWindowThreadProcessId(window, out uint processId);
        return processId == (uint)Environment.ProcessId ? window : IntPtr.Zero;
    }

    public static void ShowError(string message)
    {
        if (OperatingSystem.IsWindows()) MessageBoxW(IntPtr.Zero, message, "King's Valley I - Cartridge setup", 0x10);
    }

    [SupportedOSPlatform("windows")]
    private static string? SelectWindows(IntPtr owner)
    {
        const int capacity = 4096;
        string previousDirectory = Environment.CurrentDirectory;
        IntPtr buffer = Marshal.AllocHGlobal(capacity * 2);
        IntPtr filter = Marshal.StringToHGlobalUni("MSX cartridge, expanded disk or ZIP\0*.rom;*.bin;*.dsk;*.zip\0All files\0*.*\0\0");
        IntPtr title = Marshal.StringToHGlobalUni("King's Valley I - Select your original cartridge or expanded disk (ROM, BIN, DSK or ZIP)");
        try
        {
            Marshal.WriteInt16(buffer, 0);
            var dialog = new OpenFileName
            {
                Size = (uint)Marshal.SizeOf<OpenFileName>(), Owner = owner, Filter = filter, FilterIndex = 1,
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
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
}

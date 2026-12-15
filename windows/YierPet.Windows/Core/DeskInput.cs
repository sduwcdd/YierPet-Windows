using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace YierPet.Windows.Core;

// The scene uses physical key positions. Never translate into text, retain a history or handle the input.
internal sealed class DeskInput(HwndSource source, Action<object> send)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Device(ushort usage, uint flags, nint target)
    {
        public ushort Page = 1, Usage = usage;
        public uint Flags = flags;
        public nint Target = target;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct Payload
    {
        [FieldOffset(0)] public ushort Scan;
        [FieldOffset(2)] public ushort KeyFlags;
        [FieldOffset(4)] public ushort MouseButtons;
        [FieldOffset(6)] public ushort VirtualKey;
        [FieldOffset(12)] public int X;
        [FieldOffset(16)] public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Packet
    {
        public uint Type, Size;
        public nint Device, Param;
        public Payload Data;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint handle, uint command, out Packet data, ref uint size, uint header);

    private readonly DispatcherTimer _motion = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private int _dx, _dy;
    internal bool Enabled { get; private set; }

    internal void SetEnabled(bool enabled)
    {
        if (Enabled == enabled) return;
        const uint sink = 0x100, remove = 1;
        uint flags = enabled ? sink : remove;
        nint target = enabled ? source.Handle : 0;
        if (!RegisterRawInputDevices([new(6, flags, target), new(2, flags, target)], 2, (uint)Marshal.SizeOf<Device>()))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        Enabled = enabled;
        if (enabled)
        {
            source.AddHook(Receive);
            _motion.Tick += Flush;
        }
        else
        {
            source.RemoveHook(Receive);
            _motion.Stop();
            _motion.Tick -= Flush;
            _dx = _dy = 0;
        }
    }

    private void Flush(object? sender, EventArgs args)
    {
        _motion.Stop();
        if (_dx != 0 || _dy != 0) send(new { kind = "mouse", dx = _dx, dy = _dy });
        _dx = _dy = 0;
    }

    private static readonly string[] Buttons = ["left", "right", "middle"];

    private nint Receive(nint hwnd, int message, nint wparam, nint lparam, ref bool handled)
    {
        if (message != 0x00FF || !Enabled) return 0;
        uint size = (uint)Marshal.SizeOf<Packet>();
        uint header = (uint)(8 + IntPtr.Size * 2);
        if (GetRawInputData(lparam, 0x10000003, out var packet, ref size, header) == uint.MaxValue) return 0;
        var data = packet.Data;
        if (packet.Type == 1 && data.VirtualKey != 255)
        {
            string? code = KeyCode(data.Scan, data.KeyFlags, data.VirtualKey);
            if (code != null) send(new { kind = "key", code, down = (data.KeyFlags & 1) == 0 });
            else send(new { kind = "activity" });
        }
        else if (packet.Type == 0)
        {
            if ((data.Scan & 1) == 0 && (data.X != 0 || data.Y != 0))
            {
                _dx += data.X; _dy += data.Y;
                if (!_motion.IsEnabled) _motion.Start();
            }
            for (int i = 0; i < 6; i++)
                if ((data.MouseButtons & (1 << i)) != 0)
                    send(new { kind = "mouseButton", button = Buttons[i / 2], down = i % 2 == 0 });
            if ((data.MouseButtons & ~63) != 0) send(new { kind = "activity" });
        }
        return 0;
    }

    private static readonly string[] Codes = ("""
        - Escape Digit1 Digit2 Digit3 Digit4 Digit5 Digit6 Digit7 Digit8 Digit9 Digit0 Minus Equal Backspace Tab
        KeyQ KeyW KeyE KeyR KeyT KeyY KeyU KeyI KeyO KeyP BracketLeft BracketRight Enter ControlLeft KeyA KeyS
        KeyD KeyF KeyG KeyH KeyJ KeyK KeyL Semicolon Quote Backquote ShiftLeft Backslash KeyZ KeyX KeyC KeyV
        KeyB KeyN KeyM Comma Period Slash ShiftRight NumpadMultiply AltLeft Space CapsLock F1 F2 F3 F4 F5
        F6 F7 F8 F9 F10 NumLock ScrollLock Numpad7 Numpad8 Numpad9 NumpadSubtract Numpad4 Numpad5 Numpad6 NumpadAdd Numpad1
        Numpad2 Numpad3 Numpad0 NumpadDecimal - - IntlBackslash F11 F12
        """).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    internal static string? KeyCode(int scan, int flags, int vk)
    {
        if (vk == 0x13) return "Pause";
        if (vk == 0x90) return "NumLock";
        if ((flags & 2) == 0) return scan > 0 && scan < Codes.Length && Codes[scan] != "-" ? Codes[scan] : null;
        return scan switch
        {
            0x1C => "NumpadEnter", 0x1D => "ControlRight", 0x35 => "NumpadDivide",
            0x37 => "PrintScreen", 0x38 => "AltRight", 0x47 => "Home", 0x48 => "ArrowUp",
            0x49 => "PageUp", 0x4B => "ArrowLeft", 0x4D => "ArrowRight", 0x4F => "End",
            0x50 => "ArrowDown", 0x51 => "PageDown", 0x52 => "Insert", 0x53 => "Delete",
            0x5B => "MetaLeft", 0x5C => "MetaRight", 0x5D => "ContextMenu", _ => null
        };
    }
}

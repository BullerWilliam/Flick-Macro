using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WallJumpMacro;

public sealed class Form1 : Form
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint VkA = 0x41;
    private const uint VkE = 0x45;
    private const uint VkSpace = 0x20;
    private const uint VkShift = 0x10;
    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventScanCode = 0x0008;
    private const uint MapVirtualKeyToScanCode = 0;
    private const int ShiftPressMilliseconds = 10;
    private const int HoldRefreshMilliseconds = 40;

    private readonly CheckBox _toggle;
    private readonly NumericUpDown _shiftDelayInput;
    private readonly Label _status;
    private readonly HookProc _hookProc;
    private readonly ManualResetEvent _stopSignal = new(false);
    private readonly object _inputLock = new();
    private IntPtr _hookHandle;
    private bool _eDown;
    private bool _aHeld;
    private bool _spaceHeld;
    private bool _shiftHeld;
    private int _isRunning;
    private int _shiftDelayMilliseconds = 100;

    public Form1()
    {
        _hookProc = KeyboardHookCallback;
        Text = "Wall Jump Macro";
        ClientSize = new Size(390, 270);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(25, 28, 35);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "Wall Jump Macro",
            Font = new Font("Segoe UI Semibold", 19F, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(22, 17)
        };

        _toggle = new CheckBox
        {
            Text = "Wall Jump Macro",
            AutoSize = true,
            ForeColor = Color.FromArgb(235, 238, 244),
            Location = new Point(25, 65),
            UseVisualStyleBackColor = true
        };
        _toggle.CheckedChanged += (_, _) =>
        {
            if (!_toggle.Checked)
            {
                StopMacro("Macro disabled");
            }

            UpdateStatus();
        };

        var delayLabel = new Label
        {
            Text = "Shift delay (ms)",
            ForeColor = Color.FromArgb(235, 238, 244),
            AutoSize = true,
            Location = new Point(25, 110)
        };

        _shiftDelayInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 10000,
            Value = 100,
            Width = 110,
            Location = new Point(250, 105),
            TextAlign = HorizontalAlignment.Right
        };
        _shiftDelayInput.ValueChanged += (_, _) =>
            Volatile.Write(ref _shiftDelayMilliseconds, (int)_shiftDelayInput.Value);

        var hint = new Label
        {
            Text = "Close Roblox chat and focus the game before pressing E",
            ForeColor = Color.FromArgb(166, 175, 190),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5F),
            Location = new Point(25, 155)
        };

        var detail = new Label
        {
            Text = "Refreshes A + Space every 40 ms · taps Shift for 10 ms",
            ForeColor = Color.FromArgb(166, 175, 190),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.1F),
            Location = new Point(25, 178)
        };

        _status = new Label
        {
            Text = "Macro off",
            ForeColor = Color.FromArgb(145, 153, 167),
            AutoSize = true,
            Location = new Point(25, 215)
        };

        Controls.AddRange([title, _toggle, delayLabel, _shiftDelayInput, hint, detail, _status]);

        Shown += (_, _) => InstallKeyboardHook();
        FormClosed += (_, _) =>
        {
            StopMacro("Macro stopped");
            RemoveKeyboardHook();
        };
    }

    private void UpdateStatus()
    {
        if (!_toggle.Checked)
        {
            SetStatus("Macro off", Color.FromArgb(145, 153, 167));
        }
        else if (Volatile.Read(ref _isRunning) != 0)
        {
            SetStatus("Running · press E to stop", Color.FromArgb(115, 214, 157));
        }
        else
        {
            SetStatus("On · close chat, then press E in Roblox", Color.FromArgb(115, 214, 157));
        }
    }

    private void SetStatus(string text, Color color)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke((Action)(() => SetStatus(text, color)));
            }
            catch (InvalidOperationException)
            {
            }

            return;
        }

        _status.Text = text;
        _status.ForeColor = color;
    }

    private void InstallKeyboardHook()
    {
        _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookProc, GetModuleHandle(null), 0);
        if (_hookHandle == IntPtr.Zero)
        {
            SetStatus("Could not install keyboard hook", Color.FromArgb(255, 135, 135));
        }
    }

    private void RemoveKeyboardHook()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr KeyboardHookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var key = Marshal.PtrToStructure<KeyboardHookData>(lParam);
            var message = unchecked((int)wParam.ToInt64());

            if (key.VirtualKey == VkE)
            {
                if (message is WmKeyUp or WmSysKeyUp)
                {
                    _eDown = false;
                }
                else if ((message is WmKeyDown or WmSysKeyDown) && !_eDown)
                {
                    _eDown = true;
                    if (Volatile.Read(ref _isRunning) != 0)
                    {
                        StopMacro("Macro stopped with E");
                    }
                    else if (_toggle.Checked && IsRobloxForeground())
                    {
                        StartMacro();
                    }
                }
            }
        }

        return CallNextHookEx(_hookHandle, code, wParam, lParam);
    }

    private bool IsRobloxForeground()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero)
        {
            return false;
        }

        GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            return false;
        }

        try
        {
            var processName = Process.GetProcessById((int)processId).ProcessName;
            return processName.StartsWith("RobloxPlayer", StringComparison.OrdinalIgnoreCase)
                || processName.Equals("Roblox", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void StartMacro()
    {
        if (Interlocked.CompareExchange(ref _isRunning, 1, 0) != 0)
        {
            return;
        }

        _stopSignal.Reset();
        var inputsSent = false;
        lock (_inputLock)
        {
            _aHeld = SendVirtualKey(VkA, keyDown: true);
            _spaceHeld = SendVirtualKey(VkSpace, keyDown: true);
            inputsSent = _aHeld && _spaceHeld;
            if (!inputsSent)
            {
                ReleaseHeldKeys();
            }
        }

        if (!inputsSent)
        {
            Interlocked.Exchange(ref _isRunning, 0);
            _stopSignal.Set();
            SetStatus("Could not send A or Space", Color.FromArgb(255, 170, 125));
            return;
        }

        SetStatus("Running · press E to stop", Color.FromArgb(115, 214, 157));
        _ = Task.Run(MacroLoop);
        _ = Task.Run(RefreshHeldKeysLoop);
    }

    private void StopMacro(string status)
    {
        var wasRunning = Interlocked.Exchange(ref _isRunning, 0) != 0;
        _stopSignal.Set();
        lock (_inputLock)
        {
            ReleaseHeldKeys();
        }

        if (wasRunning && !IsDisposed)
        {
            SetStatus(status, Color.FromArgb(166, 175, 190));
        }
    }

    private void MacroLoop()
    {
        try
        {
            while (Volatile.Read(ref _isRunning) != 0)
            {
                lock (_inputLock)
                {
                    if (Volatile.Read(ref _isRunning) == 0)
                    {
                        break;
                    }

                    if (!SendVirtualKey(VkShift, keyDown: true))
                    {
                        throw new InvalidOperationException("Could not press Shift.");
                    }

                    _shiftHeld = true;
                }

                if (_stopSignal.WaitOne(ShiftPressMilliseconds))
                {
                    break;
                }

                lock (_inputLock)
                {
                    if (_shiftHeld)
                    {
                        if (!SendVirtualKey(VkShift, keyDown: false))
                        {
                            throw new InvalidOperationException("Could not release Shift.");
                        }

                        _shiftHeld = false;
                    }
                }

                var delay = Volatile.Read(ref _shiftDelayMilliseconds);
                if (_stopSignal.WaitOne(delay))
                {
                    break;
                }
            }
        }
        catch (InvalidOperationException)
        {
            StopMacro("Input failed, macro stopped");
        }
    }

    private void RefreshHeldKeysLoop()
    {
        try
        {
            while (Volatile.Read(ref _isRunning) != 0)
            {
                if (_stopSignal.WaitOne(HoldRefreshMilliseconds))
                {
                    break;
                }

                lock (_inputLock)
                {
                    if (Volatile.Read(ref _isRunning) == 0)
                    {
                        break;
                    }

                    if (_aHeld && !SendVirtualKey(VkA, keyDown: true))
                    {
                        throw new InvalidOperationException("Could not refresh A.");
                    }

                    if (_spaceHeld && !SendVirtualKey(VkSpace, keyDown: true))
                    {
                        throw new InvalidOperationException("Could not refresh Space.");
                    }
                }
            }
        }
        catch (InvalidOperationException)
        {
            StopMacro("Input failed, macro stopped");
        }
    }

    private void ReleaseHeldKeys()
    {
        if (_shiftHeld)
        {
            SendVirtualKey(VkShift, keyDown: false);
            _shiftHeld = false;
        }

        if (_spaceHeld)
        {
            SendVirtualKey(VkSpace, keyDown: false);
            _spaceHeld = false;
        }

        if (_aHeld)
        {
            SendVirtualKey(VkA, keyDown: false);
            _aHeld = false;
        }
    }

    private static bool SendVirtualKey(uint virtualKey, bool keyDown)
    {
        var scanCode = MapVirtualKey(virtualKey, MapVirtualKeyToScanCode);
        if (scanCode == 0)
        {
            return false;
        }

        var input = new Input
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KeyboardInput
                {
                    ScanCode = (ushort)scanCode,
                    Flags = KeyEventScanCode | (keyDown ? 0 : KeyEventKeyUp)
                }
            }
        };

        return SendInput(1, [input], Marshal.SizeOf<Input>()) == 1;
    }

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VirtualKey;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public KeyboardInput Keyboard;

        [FieldOffset(0)]
        public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int DeltaX;
        public int DeltaY;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hookId, HookProc callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);
}

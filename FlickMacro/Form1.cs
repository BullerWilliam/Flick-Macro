using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FlickMacro;

public sealed class Form1 : Form
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int VkSpace = 0x20;
    private const uint InputMouse = 0;
    private const uint MouseEventMove = 0x0001;

    private readonly CheckBox _toggle;
    private readonly CheckBox _holdFlickerToggle;
    private readonly NumericUpDown _distanceInput;
    private readonly NumericUpDown _delayInput;
    private readonly Label _status;
    private readonly HookProc _hookProc;
    private readonly System.Windows.Forms.Timer _statusTimer;
    private IntPtr _hookHandle;
    private bool _spaceDown;
    private bool _holdFlickerActive;
    private int _holdFlickerDistance;
    private int _flickInProgress;

    public Form1()
    {
        _hookProc = KeyboardHookCallback;
        Text = "Flick Macro";
        ClientSize = new Size(360, 275);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(25, 28, 35);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "Flick Macro",
            Font = new Font("Segoe UI Semibold", 19F, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(22, 17)
        };

        _toggle = new CheckBox
        {
            Text = "Flick Macro",
            AutoSize = true,
            ForeColor = Color.FromArgb(235, 238, 244),
            Location = new Point(25, 64),
            UseVisualStyleBackColor = true
        };
        _toggle.CheckedChanged += (_, _) => UpdateStatus();

        _holdFlickerToggle = new CheckBox
        {
            Text = "Hold Flicker",
            AutoSize = true,
            ForeColor = Color.FromArgb(235, 238, 244),
            Location = new Point(25, 92),
            UseVisualStyleBackColor = true
        };
        _holdFlickerToggle.CheckedChanged += (_, _) =>
        {
            if (!_holdFlickerToggle.Checked)
            {
                EndHoldFlicker();
            }

            UpdateStatus();
        };

        var distanceLabel = new Label
        {
            Text = "Distance (px)",
            ForeColor = Color.FromArgb(235, 238, 244),
            AutoSize = true,
            Location = new Point(25, 133)
        };

        _distanceInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 1000,
            Value = 80,
            Width = 100,
            Location = new Point(230, 128),
            TextAlign = HorizontalAlignment.Right
        };

        var delayLabel = new Label
        {
            Text = "Flick delay (ms)",
            ForeColor = Color.FromArgb(235, 238, 244),
            AutoSize = true,
            Location = new Point(25, 175)
        };

        _delayInput = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 10000,
            Value = 100,
            Width = 100,
            Location = new Point(230, 170),
            TextAlign = HorizontalAlignment.Right
        };

        var hint = new Label
        {
            Text = "Hold Flicker keeps the cursor right until Space is released",
            ForeColor = Color.FromArgb(166, 175, 190),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5F),
            Location = new Point(25, 210)
        };

        _status = new Label
        {
            Text = "Macro off",
            ForeColor = Color.FromArgb(145, 153, 167),
            AutoSize = true,
            Location = new Point(25, 240)
        };

        Controls.AddRange([title, _toggle, _holdFlickerToggle, distanceLabel, _distanceInput, delayLabel, _delayInput, hint, _status]);

        _statusTimer = new System.Windows.Forms.Timer { Interval = 800 };
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            UpdateStatus();
        };

        Shown += (_, _) => InstallKeyboardHook();
        FormClosed += (_, _) =>
        {
            EndHoldFlicker();
            RemoveKeyboardHook();
        };
    }

    private void UpdateStatus()
    {
        if (!_toggle.Checked)
        {
            EndHoldFlicker();
            _status.Text = "Macro off";
            _status.ForeColor = Color.FromArgb(145, 153, 167);
            return;
        }

        _status.Text = _holdFlickerToggle.Checked
            ? "On · hold Space in Roblox to move, release to return"
            : "On · waiting for Roblox + Space";
        _status.ForeColor = Color.FromArgb(115, 214, 157);
    }

    private void InstallKeyboardHook()
    {
        _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookProc, GetModuleHandle(null), 0);
        if (_hookHandle == IntPtr.Zero)
        {
            _status.Text = "Could not install keyboard hook";
            _status.ForeColor = Color.FromArgb(255, 135, 135);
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

            if (key.VirtualKey == VkSpace)
            {
                if (message is WmKeyUp or WmSysKeyUp)
                {
                    _spaceDown = false;
                    EndHoldFlicker();
                }
                else if (message is WmKeyDown or WmSysKeyDown && !_spaceDown)
                {
                    _spaceDown = true;
                    if (_toggle.Checked && IsRobloxForeground())
                    {
                        if (_holdFlickerToggle.Checked)
                        {
                            BeginHoldFlicker((int)_distanceInput.Value);
                        }
                        else
                        {
                            BeginFlick((int)_distanceInput.Value, (int)_delayInput.Value);
                        }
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

    private void BeginFlick(int distance, int delayMilliseconds)
    {
        if (Interlocked.CompareExchange(ref _flickInProgress, 1, 0) != 0)
        {
            return;
        }

        _status.Text = "Flick in progress";
        _status.ForeColor = Color.FromArgb(115, 214, 157);
        _statusTimer.Stop();
        _ = Task.Run(() => PerformFlick(distance, delayMilliseconds));
    }

    private void BeginHoldFlicker(int distance)
    {
        if (Interlocked.CompareExchange(ref _flickInProgress, 1, 0) != 0)
        {
            return;
        }

        if (!SendMouseMove(distance))
        {
            Interlocked.Exchange(ref _flickInProgress, 0);
            _status.Text = "Mouse input was blocked";
            _status.ForeColor = Color.FromArgb(255, 170, 125);
            return;
        }

        _holdFlickerDistance = distance;
        _holdFlickerActive = true;
        _status.Text = "Hold Flicker active · release Space to return";
        _status.ForeColor = Color.FromArgb(115, 214, 157);
        _statusTimer.Stop();
    }

    private void EndHoldFlicker()
    {
        if (!_holdFlickerActive)
        {
            return;
        }

        var movedBack = SendMouseMove(-_holdFlickerDistance);
        _holdFlickerActive = false;
        _holdFlickerDistance = 0;
        Interlocked.Exchange(ref _flickInProgress, 0);

        _status.Text = movedBack ? "Flick returned" : "Mouse return was blocked";
        _status.ForeColor = movedBack
            ? Color.FromArgb(115, 214, 157)
            : Color.FromArgb(255, 170, 125);
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    private void PerformFlick(int distance, int delayMilliseconds)
    {
        var movedRight = SendMouseMove(distance);
        var start = Stopwatch.GetTimestamp();
        if (delayMilliseconds > 2)
        {
            Thread.Sleep(delayMilliseconds - 2);
        }

        while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < delayMilliseconds)
        {
            Thread.SpinWait(16);
        }

        var returned = SendMouseMove(-distance);

        try
        {
            if (IsDisposed || !IsHandleCreated)
            {
                Interlocked.Exchange(ref _flickInProgress, 0);
                return;
            }

            BeginInvoke((Action)(() =>
            {
                _status.Text = movedRight && returned ? "Flick sent" : "Mouse input was blocked";
                _status.ForeColor = movedRight && returned
                    ? Color.FromArgb(115, 214, 157)
                    : Color.FromArgb(255, 170, 125);
                _statusTimer.Stop();
                _statusTimer.Start();
                Interlocked.Exchange(ref _flickInProgress, 0);
            }));
        }
        catch (InvalidOperationException)
        {
            Interlocked.Exchange(ref _flickInProgress, 0);
        }
    }

    private static bool SendMouseMove(int horizontalDelta)
    {
        var input = new Input
        {
            Type = InputMouse,
            Data = new InputUnion
            {
                Mouse = new MouseInput
                {
                    DeltaX = horizontalDelta,
                    DeltaY = 0,
                    Flags = MouseEventMove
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
        public MouseInput Mouse;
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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);
}

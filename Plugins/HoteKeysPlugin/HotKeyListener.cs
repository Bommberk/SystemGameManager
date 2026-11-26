namespace HotKeysPlugin;

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using SystemGameManager.AudioManager.Service;
using SystemGameManager.Games.Entity;
using SystemGameManager.Games.Service;
using SystemGameManager.Handler;

/// <summary>
/// Global low-level keyboard hook. Keys are identified by their hardware scan code (plus extended flag),
/// falling back to the virtual key code for keys without scan code (e.g. keyboard macro keys).
/// Must be started on a thread with a message loop (the UI thread).
/// </summary>
static class HotKeyListener
{
    private const string DefaultMusicAppName = "Spotify";

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint LLKHF_EXTENDED = 0x01;
    private const int EXTENDED_FLAG = 0x100;
    private const int VIRTUAL_KEY_FLAG = 0x10000;
    private const int HID_USAGE_FLAG = 0x20000;
    private const int HID_PAGED_USAGE_FLAG = int.MinValue;
    private const int WM_INPUT = 0x00FF;
    private const uint RID_INPUT = 0x10000003;
    private const uint RIM_TYPEHID = 2;
    private const uint RIDEV_INPUTSINK = 0x100;
    private const uint RIDEV_PAGEONLY = 0x20;
    private const uint RIDI_DEVICEINFO = 0x2000000B;
    private const uint RIDI_PREPARSEDDATA = 0x20000005;
    private const int HIDP_STATUS_SUCCESS = 0x110000;
    private const int HIDP_STATUS_INCOMPATIBLE_REPORT_ID = unchecked((int)0xC011000A);
    private const int CAPTURE_TIMEOUT_MS = 1200;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList(IntPtr list, ref uint count, uint size);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(byte[] preparsedData, out HidCaps capabilities);
    [DllImport("hid.dll")]
    private static extern uint HidP_MaxUsageListLength(int reportType, ushort usagePage, byte[] preparsedData);
    [DllImport("hid.dll")]
    private static extern int HidP_GetUsagesEx(int reportType, ushort linkCollection, [Out] HidUsageAndPage[] usages,
        ref uint usageLength, byte[] preparsedData, byte[] report, uint reportLength);

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct HidCaps
    {
        [FieldOffset(46)] public ushort NumberInputButtonCaps;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HidUsageAndPage
    {
        public ushort Usage;
        public ushort UsagePage;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetKeyNameText(int lParam, StringBuilder lpString, int nSize);
    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(IntPtr hRawInput, uint command, IntPtr data, ref uint size, uint headerSize);

    /// <summary>
    /// Receives WM_INPUT for HID devices (consumer control / media keys), which macro keys often use
    /// and which never show up in the low-level keyboard hook.
    /// </summary>
    private sealed class RawInputWindow : NativeWindow
    {
        private readonly Dictionary<IntPtr, HidButtonDevice?> hidButtonDevices = new();

        private sealed class HidButtonDevice
        {
            public required byte[] PreparsedData { get; init; }
            public required int MaxUsages { get; init; }
            public Dictionary<byte, HashSet<int>> PressedByReport { get; } = new();
            public Dictionary<byte, long> PressedAt { get; } = new();
            public HashSet<byte> ReportsWithRelease { get; } = new();
        }

        public RawInputWindow()
        {
            CreateHandle(new CreateParams());
            // Consumer control, system control and the vendor-defined pages (0xFF00+) used by many macro keyboards
            var devices = new List<RAWINPUTDEVICE>
            {
                new() { usUsagePage = 0x0C, usUsage = 0, dwFlags = RIDEV_INPUTSINK | RIDEV_PAGEONLY, hwndTarget = Handle },
                new() { usUsagePage = 0x01, usUsage = 0x06, dwFlags = RIDEV_INPUTSINK, hwndTarget = Handle },
                new() { usUsagePage = 0x01, usUsage = 0x80, dwFlags = RIDEV_INPUTSINK, hwndTarget = Handle }
            };
            for (ushort page = 0xFF00; page <= 0xFF0F; page++)
            {
                devices.Add(new RAWINPUTDEVICE { usUsagePage = page, usUsage = 0, dwFlags = RIDEV_INPUTSINK | RIDEV_PAGEONLY, hwndTarget = Handle });
            }
            AddInstalledDevices(devices);

            var size = (uint)Marshal.SizeOf<RAWINPUTDEVICE>();
            if (!RegisterRawInputDevices(devices.ToArray(), (uint)devices.Count, size))
            {
                mlog("HotKeys: raw input could not be registered, registering individually.");
                foreach (var device in devices)
                {
                    if (!RegisterRawInputDevices(new[] { device }, 1, size))
                        mlog($"HotKeys: page 0x{device.usUsagePage:X} usage 0x{device.usUsage:X} failed.");
                }
            }
        }

        /// <summary>Registers every usage page/usage the connected devices announce (e.g. Razer macro interfaces).</summary>
        private void AddInstalledDevices(List<RAWINPUTDEVICE> devices)
        {
            try
            {
                uint count = 0;
                var listSize = (uint)(IntPtr.Size * 2);
                GetRawInputDeviceList(IntPtr.Zero, ref count, listSize);
                if (count == 0) return;

                var list = Marshal.AllocHGlobal((int)(count * listSize));
                try
                {
                    var found = GetRawInputDeviceList(list, ref count, listSize);
                    for (var i = 0; i < found; i++)
                    {
                        var entry = list + (int)(i * listSize);
                        var handle = Marshal.ReadIntPtr(entry);
                        var type = Marshal.ReadInt32(entry, IntPtr.Size);
                        if (type != 2) continue;

                        uint infoSize = 32;
                        var info = Marshal.AllocHGlobal((int)infoSize);
                        try
                        {
                            Marshal.WriteInt32(info, 32);
                            if (GetRawInputDeviceInfo(handle, RIDI_DEVICEINFO, info, ref infoSize) == uint.MaxValue) continue;

                            var page = (ushort)Marshal.ReadInt16(info, 20);
                            var usage = (ushort)Marshal.ReadInt16(info, 22);

                            // Mouse (page 1, usage 2) would only flood the window with input
                            if (page == 0x01 && usage == 0x02) continue;
                            if (devices.Any(d => d.usUsagePage == page && (d.usUsage == usage || (d.dwFlags & RIDEV_PAGEONLY) != 0))) continue;
                            devices.Add(new RAWINPUTDEVICE
                            {
                                usUsagePage = page,
                                usUsage = usage,
                                dwFlags = RIDEV_INPUTSINK | (usage == 0 ? RIDEV_PAGEONLY : 0),
                                hwndTarget = Handle
                            });
                        }
                        finally
                        {
                            Marshal.FreeHGlobal(info);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(list);
                }
            }
            catch (Exception ex)
            {
                mlog("HotKeys: device enumeration failed: " + ex.Message);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_INPUT)
            {
                try { HandleRawInput(m.LParam); }
                catch (Exception ex) { mlog("HotKeys: " + ex.Message); }
            }
            base.WndProc(ref m);
        }

        private void HandleRawInput(IntPtr rawInputHandle)
        {
            uint size = 0;
            var headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
            GetRawInputData(rawInputHandle, RID_INPUT, IntPtr.Zero, ref size, headerSize);
            if (size == 0) return;

            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputData(rawInputHandle, RID_INPUT, buffer, ref size, headerSize) != size) return;

                var header = Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);
                if (header.dwType == 1)
                {
                    var makeCode = Marshal.ReadInt16(buffer, (int)headerSize) & 0xFFFF;
                    var keyFlags = Marshal.ReadInt16(buffer, (int)headerSize + 2) & 0xFFFF;
                    var vKey = Marshal.ReadInt16(buffer, (int)headerSize + 6) & 0xFFFF;

                    if (vKey is 0xFF or 0)
                    {
                        if ((keyFlags & 1) == 0)
                            OnMomentaryPress(VIRTUAL_KEY_FLAG | 0x8000 | makeCode);
                        return;
                    }

                    var id = makeCode == 0
                        ? VIRTUAL_KEY_FLAG | vKey
                        : makeCode | ((keyFlags & 0x02) != 0 ? EXTENDED_FLAG : 0);
                    if ((keyFlags & 1) != 0) OnKeyUp(id, rawInputPressedKeys);
                    else OnKeyDown(id, rawInputPressedKeys);
                    return;
                }
                if (header.dwType != RIM_TYPEHID) return;

                var hidSize = Marshal.ReadInt32(buffer, (int)headerSize);
                var count = Marshal.ReadInt32(buffer, (int)headerSize + 4);
                if (hidSize < 2 || count < 1) return;

                var dataOffset = (int)headerSize + 8;
                if ((long)dataOffset + (long)hidSize * count > size)
                {
                    mlog("HotKeys: invalid HID report size.");
                    return;
                }

                for (var i = 0; i < count; i++)
                {
                    var inputReport = new byte[hidSize];
                    Marshal.Copy(buffer + dataOffset + i * hidSize, inputReport, 0, hidSize);
                    HandleHidReport(header.hDevice, inputReport);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private void HandleHidReport(IntPtr device, byte[] report)
        {
            if (!hidButtonDevices.TryGetValue(device, out var inputDevice))
            {
                inputDevice = CreateHidButtonDevice(device);
                hidButtonDevices.Add(device, inputDevice);
            }
            if (inputDevice is null) return;

            var usages = new HidUsageAndPage[inputDevice.MaxUsages];
            uint usageCount = (uint)usages.Length;
            var status = HidP_GetUsagesEx(0, 0, usages, ref usageCount, inputDevice.PreparsedData, report, (uint)report.Length);
            if (status == HIDP_STATUS_INCOMPATIBLE_REPORT_ID) return;
            if (status != HIDP_STATUS_SUCCESS)
            {
                hidButtonDevices[device] = null;
                ErrorHandler.Handle(new InvalidOperationException($"HotKeys: HID button report parsing failed (0x{status:X8})."), ErrorSeverity.Warning, showDialog: false);
                return;
            }

            var pressed = usages.Take((int)usageCount)
                .Where(item => item.Usage != 0)
                // Preserve existing consumer-control key IDs; include the page for other standard HID buttons.
                .Select(item => item.UsagePage == 0x0C || item.UsagePage >= 0x8000
                    ? HID_USAGE_FLAG | item.Usage
                    : HID_PAGED_USAGE_FLAG | (item.UsagePage << 16) | item.Usage)
                .ToHashSet();
            if (pressed.Count == 0 && report.Length != 3 && GetLegacyHidKey(report) is int legacyKey)
                pressed.Add(legacyKey);

            inputDevice.PressedByReport.TryGetValue(report[0], out var previous);
            if (previous is not null && previous.Count > 0 && pressed.Count == 0)
                inputDevice.ReportsWithRelease.Add(report[0]);
            if (pressed.Count > 0 && (previous is null || !previous.SetEquals(pressed)))
                inputDevice.PressedAt[report[0]] = Environment.TickCount64;
            inputDevice.PressedByReport[report[0]] = pressed;

            foreach (var id in pressed)
            {
                if (previous is not null && previous.Contains(id)) continue;
                OnMomentaryPress(id);
            }
            if (isCapturing && pressedKeys.Count == 0 && previous is not null &&
                previous.Except(pressed).Any(capturedKeys.Contains) && !HasCapturedKeysPressed())
            {
                FinishCapture();
            }
        }

        public bool HasCapturedKeysPressed() => hidButtonDevices.Values
            .OfType<HidButtonDevice>()
            .Any(device => device.PressedByReport.Values.Any(keys => keys.Overlaps(capturedKeys)));

        public void AddPressedKeys(HashSet<int> keys, int triggeringId)
        {
            var relatedKeys = HotKey.GetCachedHotKeys()
                .Select(hotKey => hotKey.GetKeySet())
                .Where(hotKeyKeys => hotKeyKeys.Contains(triggeringId))
                .SelectMany(hotKeyKeys => hotKeyKeys)
                .ToHashSet();
            var now = Environment.TickCount64;
            foreach (var device in hidButtonDevices.Values.OfType<HidButtonDevice>())
            {
                foreach (var entry in device.PressedByReport)
                {
                    if (!device.ReportsWithRelease.Contains(entry.Key) &&
                        (!device.PressedAt.TryGetValue(entry.Key, out var pressedAt) || now - pressedAt >= CAPTURE_TIMEOUT_MS))
                        continue;
                    keys.UnionWith(entry.Value.Where(relatedKeys.Contains));
                }
            }
        }

        private static int? GetLegacyHidKey(byte[] report)
        {
            var hash = 17;
            var hasData = false;
            for (var i = 1; i < report.Length; i++)
            {
                if (report[i] != 0) hasData = true;
                hash = unchecked(hash * 31 + report[i]);
            }
            return hasData ? HID_USAGE_FLAG | (((hash ^ (report[0] << 8)) & 0xFFFF) | 1) : null;
        }

        private HidButtonDevice? CreateHidButtonDevice(IntPtr device)
        {
            uint size = 0;
            if (GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, IntPtr.Zero, ref size) == uint.MaxValue || size == 0)
            {
                var errorCode = Marshal.GetLastWin32Error();
                ErrorHandler.Handle(new Win32Exception(errorCode, $"HotKeys: could not read HID preparsed data size (Win32 {errorCode})."), ErrorSeverity.Warning, showDialog: false);
                return null;
            }

            var buffer = Marshal.AllocHGlobal(checked((int)size));
            try
            {
                if (GetRawInputDeviceInfo(device, RIDI_PREPARSEDDATA, buffer, ref size) == uint.MaxValue)
                {
                    var errorCode = Marshal.GetLastWin32Error();
                    ErrorHandler.Handle(new Win32Exception(errorCode, $"HotKeys: could not read HID preparsed data (Win32 {errorCode})."), ErrorSeverity.Warning, showDialog: false);
                    return null;
                }
                var data = new byte[checked((int)size)];
                Marshal.Copy(buffer, data, 0, data.Length);
                var status = HidP_GetCaps(data, out var caps);
                if (status != HIDP_STATUS_SUCCESS)
                {
                    ErrorHandler.Handle(new InvalidOperationException($"HotKeys: could not read HID capabilities (0x{status:X8})."), ErrorSeverity.Warning, showDialog: false);
                    return null;
                }
                if (caps.NumberInputButtonCaps == 0) return null;

                var maxUsages = HidP_MaxUsageListLength(0, 0, data);
                if (maxUsages == 0)
                {
                    ErrorHandler.Handle(new InvalidOperationException("HotKeys: HID device reported buttons but no usage list capacity."), ErrorSeverity.Warning, showDialog: false);
                    return null;
                }
                return new HidButtonDevice
                {
                    PreparsedData = data,
                    MaxUsages = checked((int)maxUsages)
                };
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    private static RawInputWindow? rawInputWindow;
    private static readonly LowLevelKeyboardProc hookProc = HookCallback;
    private static readonly HashSet<int> pressedKeys = new();
    private static readonly HashSet<int> hookPressedKeys = new();
    private static readonly HashSet<int> rawInputPressedKeys = new();
    private static readonly HashSet<int> capturedKeys = new();
    private static readonly object inputThreadLock = new();
    private static Thread? inputThread;
    private static TaskCompletionSource<bool>? inputThreadStartup;
    private static Control? inputDispatcher;
    private static IntPtr hookHandle = IntPtr.Zero;
    private static bool isCapturing;
    private static System.Windows.Forms.Timer? captureTimeout;

    /// <summary>Raised on the hook thread once a captured combination was released.</summary>
    public static event Action<string>? KeysCaptured;

    public static Task StartAsync(CancellationToken cancellationToken)
    {
        Task startupTask;
        lock (inputThreadLock)
        {
            if (inputThread is null)
            {
                var startup = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                inputThreadStartup = startup;
                inputThread = new Thread(() => RunInputThread(startup))
                {
                    IsBackground = true,
                    Name = "HotKeys input"
                };
                inputThread.SetApartmentState(ApartmentState.STA);
                try
                {
                    inputThread.Start();
                }
                catch (Exception ex)
                {
                    inputThread = null;
                    startup.TrySetException(ex);
                }
            }

            startupTask = inputThreadStartup!.Task;
        }

        return startupTask.WaitAsync(cancellationToken);
    }

    private static void RunInputThread(TaskCompletionSource<bool> startup)
    {
        Control? dispatcher = null;
        try
        {
            dispatcher = new Control();
            _ = dispatcher.Handle;
            inputDispatcher = dispatcher;

            Task.Run(() => HotKey.GetCachedHotKeys());
            rawInputWindow = new RawInputWindow();
            hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);
            if (hookHandle == IntPtr.Zero)
            {
                var errorCode = Marshal.GetLastWin32Error();
                var message = new Win32Exception(errorCode).Message;
                var exception = new Win32Exception(errorCode, $"HotKeys: keyboard hook could not be installed (Win32 {errorCode}: {message}).");
                ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
            }

            startup.TrySetResult(true);
            Application.Run();
        }
        catch (Exception ex)
        {
            startup.TrySetException(ex);
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
        finally
        {
            try
            {
                StopCore();
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            }

            dispatcher?.Dispose();
            inputDispatcher = null;
            lock (inputThreadLock)
            {
                inputThread = null;
                inputThreadStartup = null;
            }
        }
    }

    public static async Task StopAsync()
    {
        Thread? thread;
        Task startupTask;
        lock (inputThreadLock)
        {
            thread = inputThread;
            startupTask = inputThreadStartup?.Task ?? Task.CompletedTask;
        }

        if (thread is null)
        {
            return;
        }

        try
        {
            await startupTask;
            await InvokeOnInputThreadAsync(() =>
            {
                try
                {
                    StopCore();
                }
                finally
                {
                    Application.ExitThread();
                }
            });
        }
        finally
        {
            await Task.Run(() => thread.Join());
        }
    }

    private static void StopCore()
    {
        CancelCaptureCore();
        try
        {
            lock (toggleLock)
            {
                if (baseline is not null)
                {
                    Restore(new SystemAudioService(), baseline);
                }
            }
        }
        finally
        {
            lock (toggleLock)
            {
                baseline = null;
                activeHotKey = null;
                audioOverrideLease?.Dispose();
                audioOverrideLease = null;
            }

            try
            {
                rawInputWindow?.DestroyHandle();
            }
            finally
            {
                rawInputWindow = null;
                if (hookHandle != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(hookHandle);
                    hookHandle = IntPtr.Zero;
                }
            }
        }
    }

    public static Task StartCaptureAsync()
    {
        return InvokeOnInputThreadAsync(() =>
        {
            CancelCaptureCore();
            isCapturing = true;
        });
    }

    /// <summary>Stops an in-progress capture without reporting a result (e.g. the modal was closed).</summary>
    public static Task CancelCaptureAsync()
    {
        return InvokeOnInputThreadAsync(CancelCaptureCore);
    }

    private static void CancelCaptureCore()
    {
        captureTimeout?.Dispose();
        captureTimeout = null;
        isCapturing = false;
        pressedKeys.Clear();
        hookPressedKeys.Clear();
        rawInputPressedKeys.Clear();
        capturedKeys.Clear();
    }

    private static Task InvokeOnInputThreadAsync(Action action)
    {
        var dispatcher = inputDispatcher
            ?? throw new InvalidOperationException("The HotKeys input thread is not running.");
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    action();
                    completion.TrySetResult(true);
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            }));
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }

        return completion.Task;
    }

    public static string GetKeyDisplayName(string keyCodes)
    {
        var names = new HotKey("", keyCodes).GetKeySet().Select(GetKeyName);
        return string.Join(" + ", names);
    }

    private static string GetKeyName(int id)
    {
        if (id < 0)
        {
            return $"HID 0x{(id >> 16) & 0x7FFF:X}:0x{id & 0xFFFF:X}";
        }

        if ((id & HID_USAGE_FLAG) != 0)
        {
            return (id & 0xFFFF) switch
            {
                0xB5 => "Next track",
                0xB6 => "Previous track",
                0xB7 => "Stop",
                0xCD => "Play/Pause",
                0xE2 => "Mute",
                0xE9 => "Volume up",
                0xEA => "Volume down",
                _ => $"Media/HID 0x{id & 0xFFFF:X}"
            };
        }

        if ((id & VIRTUAL_KEY_FLAG) != 0)
        {
            return GetMediaKeyName((uint)(id & 0xFFFF)) ?? $"Key 0x{id & 0xFFFF:X2}";
        }

        if ((id & EXTENDED_FLAG) != 0)
        {
            var virtualKey = MapVirtualKey((uint)(0xE000 | (id & 0xFF)), 3);
            var mediaName = GetMediaKeyName(virtualKey);
            if (mediaName is not null) return mediaName;
        }

        var lParam = ((id & 0xFF) << 16) | ((id & EXTENDED_FLAG) != 0 ? 1 << 24 : 0);
        var builder = new StringBuilder(64);
        return GetKeyNameText(lParam, builder, builder.Capacity) > 0 ? builder.ToString() : $"Scan 0x{id:X}";
    }

    private static string? GetMediaKeyName(uint virtualKey) => virtualKey switch
    {
        0xAD => "Mute",
        0xAE => "Volume down",
        0xAF => "Volume up",
        0xB0 => "Next track",
        0xB1 => "Previous track",
        0xB2 => "Stop",
        0xB3 => "Play/Pause",
        _ => null
    };

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                var message = wParam.ToInt32();
                var id = GetKeyId(info);
                if (message is WM_KEYDOWN or WM_SYSKEYDOWN) OnKeyDown(id, hookPressedKeys);
                else if (message is WM_KEYUP or WM_SYSKEYUP) OnKeyUp(id, hookPressedKeys);
            }
            catch (Exception ex)
            {
                mlog("HotKeys: " + ex.Message);
            }
        }

        return CallNextHookEx(hookHandle, nCode, wParam, lParam);
    }

    private static int GetKeyId(KBDLLHOOKSTRUCT info)
    {
        if (info.scanCode == 0)
        {
            return VIRTUAL_KEY_FLAG | (int)info.vkCode;
        }

        return (int)info.scanCode | ((info.flags & LLKHF_EXTENDED) != 0 ? EXTENDED_FLAG : 0);
    }

    private static void OnKeyDown(int id, HashSet<int> sourcePressedKeys)
    {
        if (!sourcePressedKeys.Add(id) || !pressedKeys.Add(id)) return; // duplicate source event or auto-repeat

        if (isCapturing)
        {
            capturedKeys.Add(id);
            RestartCaptureTimeout();
            return;
        }

        if (!IsRegisteredKey(id)) return;
        var pressed = pressedKeys.ToHashSet();
        rawInputWindow?.AddPressedKeys(pressed, id);
        Task.Run(() => TriggerMatchingHotKeys(pressed));
    }

    /// <summary>Quick in-memory check so ordinary typing never triggers any database or audio work.</summary>
    private static bool IsRegisteredKey(int id) =>
        HotKey.GetCachedHotKeys().Any(hotKey => hotKey.GetKeySet().Contains(id));

    private static void OnKeyUp(int id, HashSet<int> sourcePressedKeys)
    {
        if (!sourcePressedKeys.Remove(id)) return;
        if (hookPressedKeys.Contains(id) || rawInputPressedKeys.Contains(id)) return;
        pressedKeys.Remove(id);

        if (isCapturing && pressedKeys.Count == 0 && rawInputWindow?.HasCapturedKeysPressed() != true)
        {
            FinishCapture();
        }
    }

    /// <summary>
    /// HID/macro keys often report a press without a matching release, so they are handled as momentary presses
    /// and never stay in the pressed-key set.
    /// </summary>
    private static void OnMomentaryPress(int id)
    {
        if (isCapturing)
        {
            capturedKeys.Add(id);
            RestartCaptureTimeout();
            return;
        }

        var pressed = new HashSet<int>(pressedKeys) { id };
        if (!IsRegisteredKey(id)) return;
        rawInputWindow?.AddPressedKeys(pressed, id);
        Task.Run(() => TriggerMatchingHotKeys(pressed));
    }

    private static void RestartCaptureTimeout()
    {
        if (captureTimeout is null)
        {
            captureTimeout = new System.Windows.Forms.Timer { Interval = CAPTURE_TIMEOUT_MS };
            captureTimeout.Tick += (_, _) =>
            {
                if (isCapturing) FinishCapture();
            };
        }
        else
        {
            captureTimeout.Stop();
        }
        captureTimeout.Start();
    }

    private static void FinishCapture()
    {
        captureTimeout?.Dispose();
        captureTimeout = null;
        if (capturedKeys.Count == 0) return;

        isCapturing = false;
        var keyCodes = string.Join("+", capturedKeys.OrderBy(key => key));
        capturedKeys.Clear();
        KeysCaptured?.Invoke(keyCodes);
    }

    private static void TriggerMatchingHotKeys(HashSet<int> pressed)
    {
        try
        {
            var matches = HotKey.GetCachedHotKeys()
                .Where(hotKey => hotKey.GetKeySet() is { Count: > 0 } keys && keys.SetEquals(pressed))
                .ToArray();
            if (matches.Length == 0) return;

            var game = matches.Any(hotKey => !string.IsNullOrWhiteSpace(hotKey.GameSerializedName))
                ? GetGameProcess.GetRunningOpenGame()
                : null;

            var specific = matches.Where(hotKey => game is not null
                && string.Equals(hotKey.GameSerializedName, game.SerializedGameName, StringComparison.OrdinalIgnoreCase)).ToArray();
            var toRun = specific.Length > 0
                ? specific
                : matches.Where(hotKey => string.IsNullOrWhiteSpace(hotKey.GameSerializedName)).ToArray();

            foreach (var hotKey in toRun)
            {
                Activate(hotKey, game ?? GetGameProcess.GetRunningOpenGame());
            }
        }
        catch (Exception ex)
        {
            mlog("HotKeys: " + ex.Message);
        }
    }

    private sealed class AudioSnapshot
    {
        public int? MusicVolume;
        public int? GameVolume;
        public string? GameProcess;
        public string? DeviceId;
    }

    // Original state from before the first hotkey; kept until the active hotkey is pressed again
    private static AudioSnapshot? baseline;
    private static string? activeHotKey;
    private static IDisposable? audioOverrideLease;

    private static readonly object toggleLock = new();
    private static readonly Dictionary<string, long> lastActivation = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Pressing a hotkey applies it. Pressing the currently active hotkey again restores the state
    /// from before the first hotkey, even if other hotkeys were used in between.
    /// </summary>
    private static void Activate(HotKey hotKey, Game? game)
    {
        lock (toggleLock)
        {
            // The same physical key can be reported by several HID interfaces at once
            var now = Environment.TickCount64;
            if (lastActivation.TryGetValue(hotKey.Name, out var last) && now - last < 400) return;
            lastActivation[hotKey.Name] = now;

            var audio = new SystemAudioService();

            if (baseline is not null && string.Equals(activeHotKey, hotKey.Name, StringComparison.OrdinalIgnoreCase))
            {
                Restore(audio, baseline);
                baseline = null;
                activeHotKey = null;
                audioOverrideLease?.Dispose();
                audioOverrideLease = null;
                return;
            }

            // Only remember values that were not already saved by an earlier hotkey
            var musicApp = DefaultMusicAppName;
            baseline ??= new AudioSnapshot();
            audioOverrideLease ??= AudioOverrideRegistry.Acquire();
            if (hotKey.MusicVolumePercent is not null && baseline.MusicVolume is null)
                baseline.MusicVolume = audio.GetMusicAppVolume(musicApp);
            if (hotKey.GameVolumePercent is not null && game is not null && baseline.GameVolume is null)
            {
                baseline.GameVolume = audio.GetMusicAppVolume(game.ProzessName);
                baseline.GameProcess = game.ProzessName;
            }
            if (!string.IsNullOrWhiteSpace(hotKey.AudioOutputDevice) && baseline.DeviceId is null)
                baseline.DeviceId = audio.GetDefaultAudioOutputDeviceId();
            activeHotKey = hotKey.Name;

            if (hotKey.MusicVolumePercent is int musicVolume)
            {
                audio.SetMusicAudio(musicApp, musicVolume);
            }

            if (hotKey.GameVolumePercent is int gameVolume && game is not null)
            {
                audio.SetGameAudio(game.ProzessName, gameVolume);
            }

            if (!string.IsNullOrWhiteSpace(hotKey.AudioOutputDevice))
            {
                var deviceId = audio.GetAudioOutputDeviceIdByName(hotKey.AudioOutputDevice);
                if (deviceId is not null) audio.SetDefaultAudioOutputDevice(deviceId);
            }
        }
    }

    private static void Restore(SystemAudioService audio, AudioSnapshot snapshot)
    {
        if (snapshot.MusicVolume is int musicVolume)
        {
            audio.SetMusicAudio(DefaultMusicAppName, musicVolume);
        }

        if (snapshot.GameVolume is int gameVolume && snapshot.GameProcess is not null)
        {
            audio.SetGameAudio(snapshot.GameProcess, gameVolume);
        }

        if (snapshot.DeviceId is not null)
        {
            audio.SetDefaultAudioOutputDevice(snapshot.DeviceId);
        }
    }

    private static void mlog(string message)
    {
        Console.WriteLine($"======== Debug Log: {message} ============");
    }
}

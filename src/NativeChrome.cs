using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// Chrome을 일반 프로세스로 실행하고 Windows 네이티브 API로만 제어.
/// CDP, PuppeteerSharp, remote-debugging-port 일절 없음.
/// </summary>
internal sealed class NativeChrome : IDisposable {
    Process chrome;
    nint mainWindow;
    string profileDir;
    public bool IsAlive => chrome is { HasExited: false };
    public Func<bool> Cancelled = () => false;

    // Win32 API
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] static extern nint FindWindowEx(nint parent, nint after, string cls, string title);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, Input[] inputs, int size);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT rect);
    [DllImport("user32.dll")] static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc proc, nint param);
    [DllImport("user32.dll")] static extern int GetWindowText(nint h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(nint h);
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint h);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32.dll")] static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll")] static extern nint GlobalLock(nint h);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(nint h);
    [DllImport("user32.dll")] static extern short VkKeyScan(char ch);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point pt);

    delegate bool EnumWindowsProc(nint h, nint param);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint keyboardFlags;
        [FieldOffset(16)] public int mouseData;
        [FieldOffset(20)] public uint mouseFlags;
    }

    const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    const uint MOUSEEVENTF_LEFTUP = 0x0004;
    const uint KEYEVENTF_UNICODE = 0x0004;
    const uint KEYEVENTF_KEYUP = 0x0002;
    const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    const uint CF_UNICODETEXT = 13;
    const uint GMEM_MOVEABLE = 0x0002;

    static string FindChromePath() {
        var dirs = new[] {
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.ProgramFilesX86
        };
        return dirs.Select(d => Path.Combine(Environment.GetFolderPath(d), @"Google\Chrome\Application\chrome.exe"))
            .FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("Google Chrome을 설치한 뒤 다시 열어 주세요.");
    }

    public void Start(int sessionId, string url) {
        profileDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VxnqrSignup", $"NativeProfile_{sessionId}");
        Directory.CreateDirectory(profileDir);

        chrome = Process.Start(new ProcessStartInfo {
            FileName = FindChromePath(),
            Arguments = string.Join(" ", new[] {
                $"--user-data-dir=\"{profileDir}\"",
                "--no-first-run",
                "--no-default-browser-check",
                "--lang=ko-KR",
                "--disable-sync",
                "--window-size=1280,900",
                $"\"{url}\""
            }),
            UseShellExecute = false
        });
    }

    /// <summary>Chrome 메인 윈도우 핸들 찾기</summary>
    public async Task<bool> WaitForWindow(int timeoutSec = 30) {
        for (int i = 0; i < timeoutSec * 2; i++) {
            if (Cancelled()) return false;
            await Task.Delay(500);
            mainWindow = FindChromeWindow();
            if (mainWindow != 0) return true;
        }
        return false;
    }

    nint FindChromeWindow() {
        if (chrome == null || chrome.HasExited) return 0;
        // 모든 Chrome 프로세스의 PID 수집
        var chromePids = new HashSet<uint>();
        try {
            foreach (var p in Process.GetProcessesByName("chrome"))
                chromePids.Add((uint)p.Id);
        } catch { }
        if (chromePids.Count == 0) return 0;

        nint found = 0;
        EnumWindows((h, _) => {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (!chromePids.Contains(pid)) return true;
            var title = GetWindowTitle(h);
            if (title.Length > 0 && !title.Contains("DevTools") && !title.Contains("개발자 도구")) {
                found = h;
                return false;
            }
            return true;
        }, 0);
        return found;
    }

    static string GetWindowTitle(nint h) {
        int len = GetWindowTextLength(h);
        if (len == 0) return "";
        var sb = new StringBuilder(len + 1);
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>Chrome 창을 포그라운드로</summary>
    public void Activate() {
        if (mainWindow != 0) SetForegroundWindow(mainWindow);
    }

    /// <summary>주소창에 JS를 실행하고 결과를 클립보드로 받기</summary>
    public async Task<string> RunJS(string script) {
        if (!IsAlive || mainWindow == 0) throw new InvalidOperationException("Chrome이 없습니다.");
        Activate();
        await Task.Delay(100);

        // 클립보드에 결과를 넣는 JS로 감싸기
        var wrapped = $"javascript:void(document.title=JSON.stringify(({script})))";

        // Ctrl+L로 주소창 포커스
        PressKey(0x4C, ctrl: true);
        await Task.Delay(200);

        // 주소창에 JS 붙여넣기
        SetClipboardText(wrapped);
        PressKey(0x56, ctrl: true); // Ctrl+V
        await Task.Delay(100);
        PressKey(0x0D); // Enter
        await Task.Delay(500);

        // 타이틀에서 결과 읽기
        for (int i = 0; i < 20; i++) {
            await Task.Delay(200);
            mainWindow = FindChromeWindow();
            if (mainWindow == 0) continue;
            var title = GetWindowTitle(mainWindow);
            if (title.StartsWith("\"") || title.StartsWith("null") || title.StartsWith("true") || title.StartsWith("false") || title.StartsWith("{") || title.StartsWith("[") || title == "undefined") {
                // 타이틀 복원
                await Task.Delay(100);
                return title;
            }
        }
        return "null";
    }

    /// <summary>간단한 JS 실행 (결과 불필요)</summary>
    public async Task ExecJS(string script) {
        if (!IsAlive || mainWindow == 0) return;
        Activate();
        await Task.Delay(100);
        var js = $"javascript:void(({script}))";
        PressKey(0x4C, ctrl: true);
        await Task.Delay(200);
        SetClipboardText(js);
        PressKey(0x56, ctrl: true);
        await Task.Delay(100);
        PressKey(0x0D);
        await Task.Delay(300);
    }

    /// <summary>특정 좌표 클릭</summary>
    public async Task ClickAt(int x, int y) {
        SetCursorPos(x, y);
        await Task.Delay(50);
        SendInput(2, new[] {
            new Input { mouseFlags = MOUSEEVENTF_LEFTDOWN },
            new Input { mouseFlags = MOUSEEVENTF_LEFTUP }
        }, Marshal.SizeOf<Input>());
        await Task.Delay(100);
    }

    /// <summary>텍스트를 타이핑 (유니코드 SendInput)</summary>
    public async Task TypeText(string text, int delayMs = 80) {
        foreach (var ch in text) {
            if (Cancelled()) throw new OperationCanceledException();
            var inputs = new[] {
                new Input { type = 1, scan = ch, keyboardFlags = KEYEVENTF_UNICODE },
                new Input { type = 1, scan = ch, keyboardFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP }
            };
            SendInput(2, inputs, Marshal.SizeOf<Input>());
            await Task.Delay(Math.Max(1, delayMs + Random.Shared.Next(-20, 30)));
        }
    }

    /// <summary>키 누르기</summary>
    public void PressKey(ushort vk, bool ctrl = false, bool shift = false) {
        var list = new List<Input>();
        if (ctrl) list.Add(new Input { type = 1, key = 0x11, scan = (ushort)MapVirtualKey(0x11, 0), keyboardFlags = 0 });
        if (shift) list.Add(new Input { type = 1, key = 0x10, scan = (ushort)MapVirtualKey(0x10, 0), keyboardFlags = 0 });
        uint flags = vk is >= 0x21 and <= 0x28 or 0x2D or 0x2E or >= 0x5B and <= 0x5C ? KEYEVENTF_EXTENDEDKEY : 0u;
        list.Add(new Input { type = 1, key = vk, scan = (ushort)MapVirtualKey(vk, 0), keyboardFlags = flags });
        list.Add(new Input { type = 1, key = vk, scan = (ushort)MapVirtualKey(vk, 0), keyboardFlags = flags | KEYEVENTF_KEYUP });
        if (shift) list.Add(new Input { type = 1, key = 0x10, scan = (ushort)MapVirtualKey(0x10, 0), keyboardFlags = KEYEVENTF_KEYUP });
        if (ctrl) list.Add(new Input { type = 1, key = 0x11, scan = (ushort)MapVirtualKey(0x11, 0), keyboardFlags = KEYEVENTF_KEYUP });
        SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf<Input>());
    }

    /// <summary>Tab 키</summary>
    public void PressTab() => PressKey(0x09);

    /// <summary>Select 드롭다운에서 값 선택 (방향키로)</summary>
    public async Task SelectDropdownValue(string targetValue, int maxItems = 30) {
        // 드롭다운 열기 (Space 또는 Enter로 열 수 있지만, 아래 방향키가 더 안정적)
        // 먼저 Home 키로 맨 위로
        PressKey(0x24); // Home
        await Task.Delay(50);

        for (int i = 0; i < maxItems; i++) {
            if (Cancelled()) throw new OperationCanceledException();
            PressKey(0x28); // Down arrow
            await Task.Delay(80);
        }
    }

    /// <summary>페이지 타이틀로 현재 상태 추정</summary>
    public string GetCurrentTitle() {
        mainWindow = FindChromeWindow();
        return mainWindow != 0 ? GetWindowTitle(mainWindow) : "";
    }

    /// <summary>Chrome 창 위치/크기 가져오기</summary>
    public RECT GetWindowBounds() {
        GetWindowRect(mainWindow, out var rect);
        return rect;
    }

    public void SetClipboard(string text) => SetClipboardText(text);
    public string GetClipboard() => GetClipboardText();

    void SetClipboardText(string text) {
        if (!OpenClipboard(0)) return;
        try {
            EmptyClipboard();
            var bytes = Encoding.Unicode.GetBytes(text + "\0");
            var hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes.Length);
            var ptr = GlobalLock(hMem);
            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            GlobalUnlock(hMem);
            SetClipboardData(CF_UNICODETEXT, hMem);
        } finally { CloseClipboard(); }
    }

    string GetClipboardText() {
        if (!OpenClipboard(0)) return "";
        try {
            var h = GetClipboardData(CF_UNICODETEXT);
            if (h == 0) return "";
            var ptr = GlobalLock(h);
            var text = Marshal.PtrToStringUni(ptr) ?? "";
            GlobalUnlock(h);
            return text;
        } finally { CloseClipboard(); }
    }

    public void Dispose() {
        if (chrome is { HasExited: false }) {
            try { chrome.Kill(true); } catch { }
        }
        chrome = null;
    }
}

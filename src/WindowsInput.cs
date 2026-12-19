using System.Text.Json;
using System.Runtime.InteropServices;
using System.ComponentModel;

internal sealed partial class EdgeSession {
    [StructLayout(LayoutKind.Explicit, Size=40)]
    struct Input {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint keyboardFlags;
        [FieldOffset(16)] public int mouseData;
        [FieldOffset(20)] public uint mouseFlags;
    }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint handle);
    public async Task ActivateFirst() {
        await tab.BringToFrontAsync();
        if(!Desktop || Cancelled())return;
        var process=BrowserProcess;
        if(process==null)return;
        process.Refresh();
        if(process.MainWindowHandle!=0 && await ExecuteScriptAsync("!document.hidden")=="true" && (await browser.PagesAsync()).Length==1)
            SetForegroundWindow(process.MainWindowHandle);
    }
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint handle,out uint pid);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint handle,uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] events,int size);
    nint boundWindow;
    bool windowsTest;
    bool Desktop=>!testing || windowsTest;
    public async Task<bool> WaitForFocus(){
        for(int i=0;i<40 && !Cancelled() && Open;i++){
            GetWindowThreadProcessId(GetForegroundWindow(),out var owner);
            if(owner==BrowserProcess?.Id && await ExecuteScriptAsync("document.hasFocus() && !document.hidden")=="true")return true;
            await Task.Delay(250);
        }
        return false;
    }
    void CheckWindow() {
        var handle=GetForegroundWindow();
        GetWindowThreadProcessId(handle,out var pid);
        if(!Open || Cancelled() || handle==0 || BrowserProcess?.Id!=pid ||
            (boundWindow!=0 && boundWindow!=handle) || new[]{1,2,16,17,18,27,91,92}.Any(k=>GetAsyncKeyState(k)<0))
            throw new OperationCanceledException("Foreground changed");
        boundWindow=handle;
    }
    void Dispatch(params Input[] events) {
        CheckWindow();
        if(SendInput((uint)events.Length,events,Marshal.SizeOf<Input>())!=events.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    void NativeClick(Point target) {
        if(Cursor.Position!=target || GetAncestor(WindowFromPoint(target),2)!=boundWindow)
            throw new OperationCanceledException("Cursor changed");
        Dispatch(new Input{mouseFlags=2},new Input{mouseFlags=4});
    }
    void Press(ushort code) {
        uint mask=code is 35 or 36 or 40 ? 1u : 0u;
        Dispatch(new Input{type=1,key=code,keyboardFlags=mask},new Input{type=1,key=code,keyboardFlags=mask|2});
    }
    void TextKey(string ch) {
        if(ch.Any(char.IsControl))throw new OperationCanceledException();
        Dispatch(ch.SelectMany(c=>new[]{new Input{type=1,scan=c,keyboardFlags=4},
            new Input{type=1,scan=c,keyboardFlags=6}}).ToArray());
    }
    async Task NativeDate() {
        var name=JsonSerializer.Deserialize<string>(await ExecuteScriptAsync(
            "Array.from(window.__signupTarget.options).find(o=>!o.matches(':disabled')&&o.value===window.__signupValue)?.label"));
        if(string.IsNullOrWhiteSpace(name))throw new OperationCanceledException();
        await Guard();
        await PrepareList();
        await ClickTarget();
        await SelectByMouse(name);
        await Task.Delay(400);
        boundWindow=0;
        if(await ExecuteScriptAsync("document.getElementById(window.__signupTarget.id)?.value===window.__signupValue")!="true")
            throw new OperationCanceledException("Date selection changed");
    }
}
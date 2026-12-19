using PuppeteerSharp;
using System.Diagnostics;
using System.Net.Sockets;

internal sealed partial class EdgeSession {
    IBrowser browser;
    IPage tab;
    bool testing;
    Process edgeProcess;
    public bool Open => tab is { IsClosed:false } && browser is { IsConnected:true };
    public Process BrowserProcess => edgeProcess ?? browser?.Process;
    HashSet<uint> edgePids=new();
    void RefreshEdgePids() {
        edgePids.Clear();
        try {
            foreach(var p in Process.GetProcessesByName("msedge"))
                edgePids.Add((uint)p.Id);
        } catch {}
        if(edgeProcess is { HasExited:false })
            edgePids.Add((uint)edgeProcess.Id);
    }
    public bool IsEdgePid(uint pid) {
        if(edgePids.Contains(pid))return true;
        RefreshEdgePids();
        return edgePids.Contains(pid);
    }
    public event Action Navigated;
    public event Action Closed;

    static int FindFreePort() {
        var listener=new TcpListener(System.Net.IPAddress.Loopback,0);
        listener.Start();
        int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public async Task Start(bool test, int left=0, int top=0, int width=1200, int height=800,bool desktopFixture=false) {
        if(Open){await tab.BringToFrontAsync();return;}
        await Close();
        testing=test;
        windowsTest=test && desktopFixture;
        boundWindow=0;
        var path=new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolder.ProgramFilesX86}.Select(dir=>Path.Combine(Environment.GetFolderPath(dir),
            @"Microsoft\Edge\Application\msedge.exe")).FirstOrDefault(File.Exists);
        if(path==null)throw new FileNotFoundException("Microsoft Edge을 설치한 뒤 다시 열어 주세요.");

        var userDataDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VxnqrSignup","EdgeProfile");
        var debugPort=FindFreePort();

        edgeProcess=Process.Start(new ProcessStartInfo{
            FileName=path,
            Arguments=string.Join(" ",new[]{
                $"--remote-debugging-port={debugPort}",
                $"--user-data-dir=\"{userDataDir}\"",
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-background-networking",
                "--disable-client-side-phishing-detection",
                "--disable-default-apps",
                "--disable-hang-monitor",
                "--disable-popup-blocking",
                "--disable-prompt-on-repost",
                "--disable-sync",
                "--disable-component-update",
                "--metrics-recording-only",
                "--no-service-autorun",
                $"--window-position={left},{top}",
                $"--window-size={width},{height}",
                "about:blank"
            }),
            UseShellExecute=false
        });

        // 디버깅 포트가 열릴 때까지 대기
        for(int i=0;i<60;i++){
            await Task.Delay(500);
            try {
                using var tcp=new TcpClient();
                await tcp.ConnectAsync(System.Net.IPAddress.Loopback,debugPort);
                break;
            } catch { if(i>=59)throw new TimeoutException("Edge 디버깅 포트 연결 실패"); }
        }

        browser=await Puppeteer.ConnectAsync(new ConnectOptions{
            BrowserURL=$"http://127.0.0.1:{debugPort}",
            DefaultViewport=null
        });

        RefreshEdgePids();
        var active=(await browser.PagesAsync()).FirstOrDefault() ?? await browser.NewPageAsync();

        // 스텔스 패치 — ConnectAsync에서는 자동화 플래그가 없으므로 최소한만
        await active.EvaluateFunctionOnNewDocumentAsync(@"() => {
            Object.defineProperty(navigator, 'webdriver', { get: () => undefined });
        }");

        tab=active;
        active.FrameNavigatedNewDocument+=(_,e)=>{if(active==tab && e.Frame==active.MainFrame)Navigated?.Invoke();};
        active.Close+=(_,_)=>{if(active==tab)Closed?.Invoke();};
    }
    public async Task<bool> AnyWindows() {
        if(browser is not { IsConnected:true })return false;
        return (await browser.PagesAsync()).Any(p=>!p.IsClosed);
    }

    public async Task OpenManualWindows(int count,string url) {
        if(count<1 || count>10)throw new ArgumentOutOfRangeException(nameof(count));
        if(!Open || tab.Url!="about:blank")throw new InvalidOperationException("Fresh window required");
        if(!testing && url!="https://www.roblox.com/CreateAccount")throw new InvalidOperationException();
        for(int i=1;i<count;i++){
            if(Cancelled())return;
            await tab.EvaluateFunctionAsync(@"(url,offset)=>{
                window.open(url,'_blank','popup=yes,noopener=yes,width=500,height=620,left='+
                    (window.screenX+offset)+',top='+(window.screenY+offset));
            }",url,i*28);
            for(int wait=0;wait<50;wait++){
                if(Cancelled())return;
                if((await browser.PagesAsync()).Length>=i+1)break;
                await Task.Delay(100);
            }
            if((await browser.PagesAsync()).Length!=i+1)throw new InvalidOperationException("Window count mismatch");
        }
    }
    public async Task<bool> VerifyManualFixtures(int count) {
        if(!testing)throw new InvalidOperationException();
        var pages=await browser.PagesAsync();
        if(pages.Length!=count || !pages.Contains(tab))return false;
        foreach(var p in pages.Where(p=>p!=tab)){
            if(p.Url!="about:blank" || !await p.EvaluateExpressionAsync<bool>("window.opener===null && !document.querySelector('input')"))return false;
        }
        return true;
    }
    public Task Navigate(string url)=>tab.GoToAsync(url,WaitUntilNavigation.DOMContentLoaded);
    public Task Fixture(string html) {
        if(!testing)throw new InvalidOperationException();
        return tab.SetContentAsync(html);
    }
    public Task<string> ExecuteScriptAsync(string expression) {
        if(!Open)throw new InvalidOperationException("Edge 창을 다시 열어 주세요.");
        var guard=testing?"true":"location.origin==='https://www.roblox.com'";
        return tab.EvaluateExpressionAsync<string>("("+guard+") ? JSON.stringify(("+expression+")) : 'null'");
    }
    public async Task Close() {
        var previous=browser;
        tab=null;
        browser=null;
        if(previous!=null){
            try { await previous.DisposeAsync(); } catch {}
        }
        if(edgeProcess is { HasExited:false }){
            try { edgeProcess.Kill(true); } catch {}
            edgeProcess=null;
        }
    }
}

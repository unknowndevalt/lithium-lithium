using PuppeteerSharp;

internal sealed partial class EdgeSession {
    IBrowser browser;
    IPage tab;
    bool testing;
    public bool Open => tab is { IsClosed:false } && browser is { IsConnected:true };
    public event Action Navigated;
    public event Action Closed;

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
        browser=await Puppeteer.LaunchAsync(new LaunchOptions{
            ExecutablePath=path, Headless=!Desktop, Pipe=true, DefaultViewport=null,
            Args=new[]{"--no-first-run","--no-default-browser-check",
                "--disable-blink-features=AutomationControlled",
                "--disable-features=AutomationControlled",
                "--disable-infobars",
                $"--window-position={left},{top}",$"--window-size={width},{height}"}
        });
        var active=(await browser.PagesAsync()).FirstOrDefault() ?? await browser.NewPageAsync();
        await active.EvaluateFunctionOnNewDocumentAsync(@"() => {
            Object.defineProperty(navigator, 'webdriver', { get: () => undefined });
            delete navigator.__proto__.webdriver;
            const orig = window.chrome?.runtime?.sendMessage;
            window.chrome = { runtime: { sendMessage: orig }, app: { isInstalled: false } };
            Object.defineProperty(navigator, 'plugins', { get: () => [1,2,3,4,5] });
            Object.defineProperty(navigator, 'languages', { get: () => ['ko-KR','ko','en-US','en'] });
            const getParameter = WebGLRenderingContext.prototype.getParameter;
            WebGLRenderingContext.prototype.getParameter = function(p) {
                if (p === 37445) return 'Intel Inc.';
                if (p === 37446) return 'Intel Iris OpenGL Engine';
                return getParameter.call(this, p);
            };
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
        if(previous!=null)await previous.DisposeAsync();
    }
}
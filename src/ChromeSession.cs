using PuppeteerSharp;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;

internal sealed class ChromeSession : IAsyncDisposable {
    IBrowser browser;
    IPage tab;
    Process chromeProcess;
    string profileDir;
    int debugPort;
    public bool Open => tab is { IsClosed:false } && browser is { IsConnected:true };
    public bool Connected => browser is { IsConnected:true };
    public event Action Navigated;
    public event Action Closed;
    public Func<bool> Cancelled = () => false;
    int page;

    static string FindChrome() {
        var candidates = new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
        };
        return candidates.FirstOrDefault(File.Exists)
            ?? throw new FileNotFoundException("Google Chrome을 설치한 뒤 다시 열어 주세요.");
    }

    static int FindFreePort() {
        var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public async Task Start(int sessionId) {
        if (Open) return;
        await DisposeAsync();

        profileDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VxnqrSignup", $"ChromeProfile_{sessionId}");
        Directory.CreateDirectory(profileDir);
        debugPort = FindFreePort();

        // Chrome을 Process.Start로 직접 실행 — CDP 감지 최소화
        chromeProcess = Process.Start(new ProcessStartInfo {
            FileName = FindChrome(),
            Arguments = string.Join(" ", new[] {
                $"--remote-debugging-port={debugPort}",
                $"--user-data-dir=\"{profileDir}\"",
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-background-networking",
                "--disable-sync",
                "--disable-component-update",
                "--disable-default-apps",
                "--disable-popup-blocking",
                "--disable-prompt-on-repost",
                "--disable-hang-monitor",
                "--disable-client-side-phishing-detection",
                "--metrics-recording-only",
                "--no-service-autorun",
                "--lang=ko-KR",
                "--window-size=1280,800",
                "about:blank"
            }),
            UseShellExecute = false
        });

        // 디버깅 포트 대기
        for (int i = 0; i < 60; i++) {
            await Task.Delay(500);
            try {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(System.Net.IPAddress.Loopback, debugPort);
                break;
            } catch { if (i >= 59) throw new TimeoutException("Chrome 디버깅 포트 연결 실패"); }
        }

        await Connect();
    }

    async Task Connect() {
        browser = await Puppeteer.ConnectAsync(new ConnectOptions {
            BrowserURL = $"http://127.0.0.1:{debugPort}",
            DefaultViewport = null
        });

        tab = (await browser.PagesAsync()).FirstOrDefault() ?? await browser.NewPageAsync();
        tab.FrameNavigatedNewDocument += (_, e) => { if (e.Frame == tab.MainFrame) { Interlocked.Increment(ref page); Navigated?.Invoke(); } };
        tab.Close += (_, _) => Closed?.Invoke();
    }

    /// <summary>Chrome을 디버깅 포트 없이 재시작 — 캡차 풀이용 클린 모드</summary>
    public async Task RestartClean(string url = "https://www.roblox.com/CreateAccount") {
        // 현재 페이지 URL 가져오기
        string currentUrl = url;
        if (Open) {
            try { var u = await tab.EvaluateExpressionAsync<string>("location.href"); if (!string.IsNullOrEmpty(u)) currentUrl = u; } catch {}
        }

        // CDP 끊기 + Chrome 종료
        if (browser != null) { try { browser.Disconnect(); } catch {} }
        tab = null; browser = null;
        if (chromeProcess is { HasExited: false }) {
            try { chromeProcess.Kill(true); } catch {}
            await Task.Delay(1500);
        }
        chromeProcess = null;

        // 디버깅 포트 없이 순수 Chrome으로 재실행 — 현재 URL 직접 열기
        chromeProcess = Process.Start(new ProcessStartInfo {
            FileName = FindChrome(),
            Arguments = string.Join(" ", new[] {
                $"--user-data-dir=\"{profileDir}\"",
                "--no-first-run",
                "--no-default-browser-check",
                "--lang=ko-KR",
                "--window-size=1280,800",
                $"\"{currentUrl}\""
            }),
            UseShellExecute = false
        });
    }

    /// <summary>클린 Chrome을 죽이고 디버깅 포트 붙여서 재시작</summary>
    public async Task RestartWithDebug() {
        if (chromeProcess is { HasExited: false }) {
            try { chromeProcess.Kill(true); } catch {}
            await Task.Delay(1000);
        }
        chromeProcess = null;
        tab = null; browser = null;

        debugPort = FindFreePort();
        chromeProcess = Process.Start(new ProcessStartInfo {
            FileName = FindChrome(),
            Arguments = string.Join(" ", new[] {
                $"--remote-debugging-port={debugPort}",
                $"--user-data-dir=\"{profileDir}\"",
                "--no-first-run",
                "--no-default-browser-check",
                "--lang=ko-KR",
                "--restore-last-session",
                "--window-size=1280,800"
            }),
            UseShellExecute = false
        });

        for (int i = 0; i < 60; i++) {
            await Task.Delay(500);
            try {
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(System.Net.IPAddress.Loopback, debugPort);
                break;
            } catch { if (i >= 59) throw new TimeoutException("Chrome 재연결 실패"); }
        }
        await Connect();
    }

    public async Task Navigate(string url) {
        if (!Open) throw new InvalidOperationException("Chrome을 다시 열어 주세요.");
        await tab.GoToAsync(url, WaitUntilNavigation.DOMContentLoaded);
    }

    public async Task<string> Eval(string expression) {
        if (!Open) throw new InvalidOperationException("Chrome을 다시 열어 주세요.");
        return await tab.EvaluateExpressionAsync<string>("JSON.stringify((" + expression + "))");
    }

    public async Task SetDate(string birthday) {
        var parts = birthday.Split('-');
        var year = parts[0];
        var months = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec".Split(' ');
        var month = months[int.Parse(parts[1]) - 1];
        var day = parts[2];

        var dropdowns = new[] { ("YearDropdown", year), ("MonthDropdown", month), ("DayDropdown", day) };
        foreach (var (id, value) in dropdowns) {
            if (Cancelled()) throw new OperationCanceledException();
            await tab.SelectAsync("#" + id, value);
            await tab.EvaluateExpressionAsync(@"(()=>{
                const el=document.getElementById(" + JsonSerializer.Serialize(id) + @");
                el.dispatchEvent(new Event('input',{bubbles:true}));
                el.dispatchEvent(new Event('change',{bubbles:true}));
            })()");
            await Task.Delay(Random.Shared.Next(150, 300));
        }
    }

    public async Task TypeField(string id, string text) {
        if (Cancelled()) throw new OperationCanceledException();
        await tab.EvaluateExpressionAsync("document.getElementById(" + JsonSerializer.Serialize(id) + ")?.focus()");
        await Task.Delay(100);

        int rate = Random.Shared.Next(450, 601);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < text.Length; i++) {
            if (Cancelled()) throw new OperationCanceledException();
            int wait = (int)Math.Round((i + 1) * 60000.0 / rate - timer.Elapsed.TotalMilliseconds);
            await Task.Delay(Math.Max(30, wait));

            var ch = text[i].ToString();
            var args = JsonSerializer.Serialize(new[] { id, text[..i], ch, i == text.Length - 1 ? "true" : "false" });
            var result = await Eval(@"(()=>{
                const [id,prefix,ch,last]=JSON.parse(" + JsonSerializer.Serialize(args) + @");
                const expected=id==='signup-password'?'password':'text';
                const el=document.getElementById(id);
                if(!el||el.type!==expected||el.disabled||el.readOnly)return 'wait';
                if(el.value!==prefix)return el.value===prefix+ch?'ok':'changed';
                const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;
                set.call(el,prefix+ch);
                el.dispatchEvent(new InputEvent('input',{bubbles:true,data:ch,inputType:'insertText'}));
                if(last==='true'){el.dispatchEvent(new Event('change',{bubbles:true}));el.blur();}
                return el.value===prefix+ch?'ok':'wait';
            })()");
            var state = JsonSerializer.Deserialize<string>(result);
            if (state == "ok") continue;
            if (state == "wait") { i--; await Task.Delay(300); continue; }
            throw new Exception($"입력 실패: {id} {i + 1}번째 글자 ({state})");
        }
    }

    public async Task ClickSignup() {
        if (Cancelled()) throw new OperationCanceledException();
        await tab.EvaluateExpressionAsync(@"(()=>{
            const btn=document.getElementById('signup-button');
            if(btn && !btn.disabled) btn.click();
        })()");
    }

    public async Task HandleConsent() {
        for (int i = 0; i < 30; i++) {
            if (Cancelled()) throw new OperationCanceledException();
            await Task.Delay(1000);

            var state = await Eval(@"(()=>{
                const clean=s=>s.replace(/[\s.。]/g,'');
                const body=clean(document.body.innerText);
                if(!body.includes('동의필요'))return 'waiting';
                const boxes=[...document.querySelectorAll('input[type=checkbox],[role=checkbox]')]
                    .filter(e=>!e.querySelector('input'));
                if(boxes.length!==6)return 'review';
                for(let j=1;j<=4;j++){
                    const box=boxes[j];
                    const checked=box.matches('input')?box.checked:box.getAttribute('aria-checked')==='true';
                    if(!checked){box.click();return 'checking';}
                }
                const opt=boxes[5];
                const optChecked=opt.matches('input')?opt.checked:opt.getAttribute('aria-checked')==='true';
                if(optChecked)return 'optional';
                const agree=[...document.querySelectorAll('button,[role=button]')]
                    .find(e=>clean(e.innerText)==='동의');
                if(!agree||agree.disabled)return 'waiting';
                agree.click();
                return 'agreed';
            })()");
            var s = JsonSerializer.Deserialize<string>(state);
            if (s == "agreed") return;
            if (s == "optional") throw new Exception("선택 약관이 체크되어 있습니다.");
            if (s == "review") throw new Exception("약관 구조가 변경되었습니다.");
        }
        throw new TimeoutException("약관 처리 시간 초과");
    }

    public async Task<bool> HasUsernameError() {
        var result = await Eval(@"(()=>{
            const text=document.body?.innerText||'';
            return text.includes('부적절') || text.includes('이미 사용') || text.includes('already in use') ||
                   text.includes('not appropriate') || text.includes('not allowed') ||
                   !!document.querySelector('#signup-username-input-validation-error,#signup-username ~ .input-validation-error,.input-field-error');
        })()");
        return result == "true";
    }

    public async Task ClearAndRetype(string id, string newValue) {
        await tab.EvaluateExpressionAsync(@"(()=>{
            const el=document.getElementById(" + JsonSerializer.Serialize(id) + @");
            if(el){
                const set=Object.getOwnPropertyDescriptor(HTMLInputElement.prototype,'value').set;
                set.call(el,'');
                el.dispatchEvent(new Event('input',{bubbles:true}));
                el.focus();
            }
        })()");
        await Task.Delay(200);
        await TypeField(id, newValue);
    }

    public async Task<string> GetArkoseKey() {
        var key = await Eval(@"(()=>{
            const el=document.querySelector('[data-public-key],[data-pkey]');
            if(el) return el.getAttribute('data-public-key')||el.getAttribute('data-pkey');
            const scripts=[...document.querySelectorAll('script')];
            for(const s of scripts){
                const m=s.textContent.match(/publicKey[\x27\x22:\s]*[\x27\x22]([\w-]+)/);
                if(m)return m[1];
            }
            const iframes=[...document.querySelectorAll('iframe[src*=arkoselabs],iframe[src*=funcaptcha]')];
            for(const f of iframes){
                const m=f.src.match(/pk=([\w-]+)/);
                if(m)return m[1];
            }
            return null;
        })()");
        return JsonSerializer.Deserialize<string>(key);
    }

    public async Task InjectArkoseToken(string token) {
        var safeToken = JsonSerializer.Serialize(token);
        await tab.EvaluateExpressionAsync(@"(()=>{
            const t=" + safeToken + @";
            const cb=window.__arkoseCallback||window.ArkoseEnforcement?.callback;
            if(typeof cb==='function')cb({token:t});
            document.querySelectorAll('input[name=fc-token],input[id*=captcha],input[name*=captcha]')
                .forEach(el=>{el.value=t;el.dispatchEvent(new Event('change',{bubbles:true}));});
            document.querySelectorAll('iframe[src*=arkoselabs],iframe[src*=funcaptcha]').forEach(f=>f.remove());
        })()");
    }

    public async Task<bool> IsOnSignupPage() {
        var result = await Eval("location.origin==='https://www.roblox.com' && /createaccount/i.test(location.pathname) && !!document.getElementById('signup-button')");
        return result == "true";
    }

    public async Task<bool> IsSignupComplete() {
        var result = await Eval("!location.pathname.toLowerCase().includes('createaccount')");
        return result == "true";
    }

    public async Task<bool> HasCaptcha() {
        var result = await Eval(@"(()=>{
            const text=document.body?.innerText||'';
            const html=document.body?.innerHTML||'';
            if(text.includes('길게 누르') || text.includes('자동 프로그램') ||
               text.includes('Press and Hold') || text.includes('Verify you are'))return true;
            if(document.querySelector('[data-public-key],[data-pkey]'))return true;
            if(document.querySelector('iframe[src*=arkoselabs],iframe[src*=funcaptcha]'))return true;
            if(document.querySelector('[aria-modal=true]:not([hidden])') &&
               (html.includes('captcha') || html.includes('arkose') || html.includes('funcaptcha')))return true;
            if(document.querySelector('#challenge-container,#fc-iframe-wrap,.challenge-container'))return true;
            return false;
        })()");
        return result == "true";
    }

    /// <summary>Chrome 프로세스가 아직 살아있는지</summary>
    public bool IsChromeAlive => chromeProcess is { HasExited: false };

    public async ValueTask DisposeAsync() {
        var prev = browser;
        tab = null;
        browser = null;
        if (prev != null) {
            try { prev.Disconnect(); } catch {}
        }
        if (chromeProcess is { HasExited: false }) {
            try { chromeProcess.Kill(true); } catch {}
            chromeProcess = null;
        }
    }
}

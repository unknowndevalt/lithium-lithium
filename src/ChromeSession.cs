using PuppeteerSharp;
using System.Text.Json;

internal sealed class ChromeSession : IAsyncDisposable {
    IBrowser browser;
    IPage tab;
    public bool Open => tab is { IsClosed:false } && browser is { IsConnected:true };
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

    public async Task Start(int sessionId) {
        if (Open) return;
        await DisposeAsync();

        var profileDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VxnqrSignup", $"ChromeProfile_{sessionId}");
        Directory.CreateDirectory(profileDir);

        browser = await Puppeteer.LaunchAsync(new LaunchOptions {
            ExecutablePath = FindChrome(),
            Headless = true,
            DefaultViewport = new ViewPortOptions { Width = 1280, Height = 800 },
            Args = new[] {
                "--no-first-run",
                "--no-default-browser-check",
                "--disable-background-networking",
                "--disable-sync",
                "--disable-component-update",
                "--disable-default-apps",
                "--disable-extensions",
                "--disable-popup-blocking",
                "--disable-prompt-on-repost",
                "--disable-hang-monitor",
                "--disable-client-side-phishing-detection",
                "--metrics-recording-only",
                "--no-service-autorun",
                "--lang=ko-KR",
                $"--user-data-dir={profileDir}"
            }
        });

        tab = (await browser.PagesAsync()).FirstOrDefault() ?? await browser.NewPageAsync();
        await tab.SetUserAgentAsync("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        tab.FrameNavigatedNewDocument += (_, e) => { if (e.Frame == tab.MainFrame) { Interlocked.Increment(ref page); Navigated?.Invoke(); } };
        tab.Close += (_, _) => Closed?.Invoke();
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
            await Task.Delay(Random.Shared.Next(400, 800));
        }
    }

    public async Task TypeField(string id, string text) {
        if (Cancelled()) throw new OperationCanceledException();
        await tab.EvaluateExpressionAsync("document.getElementById(" + JsonSerializer.Serialize(id) + ")?.focus()");
        await Task.Delay(100);

        int rate = Random.Shared.Next(250, 351);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < text.Length; i++) {
            if (Cancelled()) throw new OperationCanceledException();
            int wait = (int)Math.Round((i + 1) * 60000.0 / rate - timer.Elapsed.TotalMilliseconds);
            await Task.Delay(Math.Max(80, wait));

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
                const labels=['필수및선택적약관을포함한모든약관에동의합니다',
                    '사용자계약의이용약관을검토했고이에동의하며개인정보처리방침을인정합니다',
                    '개인정보의제삼자제공에동의합니다','개인정보국외이전에동의합니다',
                    '필수개인정보의수집및처리에동의합니다','선택적개인정보의수집및처리에동의합니다'];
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
        var result = await Eval(@"!!(document.querySelector('[data-public-key],[data-pkey]') ||
            document.querySelector('iframe[src*=arkoselabs],iframe[src*=funcaptcha]') ||
            document.body.innerText.includes('길게 누르') ||
            document.body.innerText.includes('자동 프로그램'))");
        return result == "true";
    }

    public async ValueTask DisposeAsync() {
        var prev = browser;
        tab = null;
        browser = null;
        if (prev != null) {
            try { await prev.CloseAsync(); } catch {}
            try { await prev.DisposeAsync(); } catch {}
        }
    }
}

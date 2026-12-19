/// <summary>
/// 네이티브 Chrome으로 Roblox 가입을 처리.
/// JS 실행은 F12 콘솔에 붙여넣기로 — CDP 흔적 없음.
/// </summary>
internal sealed class SignupWorker {
    readonly NativeChrome chrome = new();
    readonly Action<string> log;
    public Func<bool> Cancelled { get => chrome.Cancelled; set => chrome.Cancelled = value; }
    public bool IsAlive => chrome.IsAlive;

    public SignupWorker(Action<string> log) => this.log = log;

    /// <summary>F12 콘솔에서 JS 실행하고 결과를 클립보드로 받기</summary>
    async Task<string> ConsoleEval(string script) {
        if (!chrome.IsAlive) throw new InvalidOperationException("Chrome이 없습니다.");
        chrome.Activate();
        await Task.Delay(100);

        // 결과를 클립보드에 넣는 JS로 감싸기
        var wrapped = $"copy(JSON.stringify(({script})))";

        // 콘솔에 붙여넣고 실행
        chrome.SetClipboard(wrapped);
        await Task.Delay(50);
        chrome.PressKey(0x56, ctrl: true); // Ctrl+V
        await Task.Delay(100);
        chrome.PressKey(0x0D); // Enter
        await Task.Delay(500);

        // 클립보드에서 결과 읽기
        return chrome.GetClipboard();
    }

    /// <summary>F12 콘솔에서 JS 실행 (결과 불필요)</summary>
    async Task ConsoleExec(string script) {
        if (!chrome.IsAlive) return;
        chrome.Activate();
        await Task.Delay(100);
        chrome.SetClipboard(script);
        await Task.Delay(50);
        chrome.PressKey(0x56, ctrl: true);
        await Task.Delay(100);
        chrome.PressKey(0x0D);
        await Task.Delay(400);
    }

    /// <summary>F12 개발자 도구 열고 콘솔 탭으로 전환</summary>
    async Task OpenConsole() {
        chrome.Activate();
        await Task.Delay(200);
        // F12로 DevTools 열기
        chrome.PressKey(0x7B); // F12
        await Task.Delay(2000);
        // Ctrl+Shift+J로 콘솔 직접 열기 (더 안정적)
        // 이미 열려있으면 콘솔로 전환됨
        chrome.PressKey(0x4A, ctrl: true, shift: true); // Ctrl+Shift+J
        await Task.Delay(1000);

        // 콘솔에 "allow pasting" 치기 — Chrome이 처음 붙여넣기 시 경고함
        chrome.SetClipboard("allow pasting");
        chrome.PressKey(0x56, ctrl: true);
        await Task.Delay(100);
        chrome.PressKey(0x0D);
        await Task.Delay(500);

        // 콘솔 clear
        chrome.PressKey(0x4C, ctrl: true); // Ctrl+L (콘솔 클리어)
        await Task.Delay(300);
    }

    /// <summary>페이지 패널로 포커스 돌리기 (F6 또는 Ctrl+1)</summary>
    async Task FocusPage() {
        // DevTools에서 페이지로 포커스 전환
        chrome.PressKey(0x75); // F6 — 패널 간 전환
        await Task.Delay(200);
    }

    /// <summary>콘솔 패널로 포커스</summary>
    async Task FocusConsole() {
        chrome.PressKey(0x4A, ctrl: true, shift: true); // Ctrl+Shift+J
        await Task.Delay(300);
    }

    public async Task<bool> Run(int sessionId, string username, string password, string birthday) {
        try {
            log("Chrome 시작...");
            chrome.Start(sessionId, "https://www.roblox.com/CreateAccount");

            log("Chrome 창 대기...");
            if (!await chrome.WaitForWindow(30)) { log("Chrome 창을 찾지 못했습니다."); return false; }
            await Task.Delay(3000);

            // 페이지 로딩 대기
            log("페이지 로딩 대기...");
            bool navigated = false;
            for (int i = 0; i < 40; i++) {
                if (Cancelled()) return false;
                await Task.Delay(1000);
                var title = chrome.GetCurrentTitle();
                var lower = title.ToLower();

                // 복원 팝업 or 새 탭 → 주소창에 URL 직접 입력
                if (title.Contains("복원") || title.Contains("restore") || lower.Contains("새 탭") || lower.Contains("new tab") || title.Length == 0) {
                    if (!navigated) {
                        log("복원 팝업 감지 — 로블록스로 이동...");
                        chrome.Activate();
                        await Task.Delay(300);
                        chrome.PressKey(0x4C, ctrl: true); // Ctrl+L 주소창
                        await Task.Delay(300);
                        await chrome.TypeText("https://www.roblox.com/CreateAccount", 10);
                        await Task.Delay(100);
                        chrome.PressKey(0x0D); // Enter
                        navigated = true;
                        await Task.Delay(3000);
                    }
                    continue;
                }

                if (lower.Contains("roblox") || lower.Contains("로블록스") || lower.Contains("createaccount") || lower.Contains("가입")) break;
                if (i == 39) { log($"페이지 로딩 실패 (타이틀: {title})"); return false; }
            }
            await Task.Delay(2000);

            // F12 콘솔 열기
            log("콘솔 열기...");
            await OpenConsole();

            // === 생년월일 ===
            log("생년월일 입력...");
            var parts = birthday.Split('-');
            var year = parts[0];
            var months = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec".Split(' ');
            var month = months[int.Parse(parts[1]) - 1];
            var day = parts[2];

            await FocusConsole();
            await ConsoleExec($@"
                const set=(id,v)=>{{const el=document.getElementById(id);
                    if(!el)return;
                    Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(el,v);
                    el.dispatchEvent(new Event('input',{{bubbles:true}}));
                    el.dispatchEvent(new Event('change',{{bubbles:true}}));
                }};
                set('YearDropdown','{year}');
                set('MonthDropdown','{month}');
                set('DayDropdown','{day}')
            ");
            await Task.Delay(500);

            // === 사용자 이름 — 콘솔로 포커스 후 페이지에서 타이핑 ===
            log($"사용자 이름: {username}");
            await FocusConsole();
            await ConsoleExec("document.getElementById('signup-username')?.focus()");
            await Task.Delay(200);
            await FocusPage();
            await Task.Delay(200);
            await chrome.TypeText(username, 60);
            await Task.Delay(500);

            // === 비밀번호 ===
            log("비밀번호 입력...");
            await FocusConsole();
            await ConsoleExec("document.getElementById('signup-password')?.focus()");
            await Task.Delay(200);
            await FocusPage();
            await Task.Delay(200);
            await chrome.TypeText(password, 60);
            await Task.Delay(800);

            // === 입력 확인 ===
            await FocusConsole();
            var check = await ConsoleEval(
                "document.getElementById('signup-username')?.value?.length+','+document.getElementById('signup-password')?.value?.length");
            log($"입력 확인: {check}");

            // 닉네임 에러
            await Task.Delay(500);
            await FocusConsole();
            var nameErr = await ConsoleEval(
                "document.body.innerText.includes('부적절')||document.body.innerText.includes('이미 사용')");
            if (nameErr?.Contains("true") == true) {
                log("닉네임 거부됨.");
                return false;
            }

            // === 가입 버튼 ===
            log("가입 버튼 클릭...");
            await FocusConsole();
            await ConsoleExec("document.getElementById('signup-button')?.click()");
            await Task.Delay(3000);

            // === 약관 ===
            log("약관 대기...");
            for (int w = 0; w < 30; w++) {
                if (Cancelled()) return false;
                await Task.Delay(2000);
                if (!chrome.IsAlive) { log("Chrome 닫힘."); return false; }

                await FocusConsole();
                var state = await ConsoleEval("document.body.innerText.replace(/\\s/g,'').includes('동의필요')");
                if (state?.Contains("true") == true) {
                    log("약관 동의 처리...");
                    await ConsoleExec(@"
                        (()=>{
                            const boxes=[...document.querySelectorAll('input[type=checkbox],[role=checkbox]')]
                                .filter(e=>!e.querySelector('input'));
                            if(boxes.length>=6){
                                for(let j=1;j<=4;j++){
                                    const box=boxes[j];
                                    const c=box.matches('input')?box.checked:box.getAttribute('aria-checked')==='true';
                                    if(!c)box.click();
                                }
                            }
                        })()
                    ");
                    await Task.Delay(1500);
                    await ConsoleExec(@"
                        (()=>{
                            const clean=s=>s.replace(/[\s.。]/g,'');
                            const agree=[...document.querySelectorAll('button,[role=button]')]
                                .find(e=>clean(e.innerText)==='동의');
                            if(agree&&!agree.disabled)agree.click();
                        })()
                    ");
                    log("약관 완료.");
                    await Task.Delay(2000);
                    break;
                }

                // 가입 완료 확인
                var urlCheck = await ConsoleEval("!location.pathname.toLowerCase().includes('createaccount')");
                if (urlCheck?.Contains("true") == true) {
                    log("✓ 가입 성공!");
                    return true;
                }
            }

            // === 캡차 대기 ===
            log("캡차 / 완료 대기...");
            for (int w = 0; w < 180; w++) {
                if (Cancelled()) return false;
                await Task.Delay(2000);
                if (!chrome.IsAlive) { log("Chrome 닫힘."); return false; }

                // 완료 확인
                await FocusConsole();
                var done = await ConsoleEval("!location.pathname.toLowerCase().includes('createaccount')");
                if (done?.Contains("true") == true) {
                    log("✓ 가입 성공!");
                    return true;
                }

                // 캡차 감지
                var captcha = await ConsoleEval(@"
                    document.body.innerText.includes('자동 프로그램')||
                    document.body.innerText.includes('길게 누르')");
                if (captcha?.Contains("true") == true) {
                    if (w % 15 == 0) {
                        log("⚠ 캡차! Chrome 창에서 직접 풀어주세요!");
                        System.Media.SystemSounds.Exclamation.Play();
                    }
                }
            }

            log("시간 초과.");
            return false;
        } catch (OperationCanceledException) {
            log("중지됨.");
            return false;
        } catch (Exception ex) {
            log($"오류: {ex.Message}");
            return false;
        }
    }

    public void Dispose() => chrome.Dispose();
}

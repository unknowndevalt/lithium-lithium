using System.Text.Json;

/// <summary>
/// 네이티브 Chrome으로 Roblox 가입을 처리.
/// CDP 없음 — JS 실행은 주소창 javascript: 프로토콜 사용.
/// 입력은 SendInput, 드롭다운은 Tab+방향키.
/// </summary>
internal sealed class SignupWorker {
    readonly NativeChrome chrome = new();
    readonly Action<string> log;
    public Func<bool> Cancelled { get => chrome.Cancelled; set => chrome.Cancelled = value; }
    public bool IsAlive => chrome.IsAlive;

    public SignupWorker(Action<string> log) => this.log = log;

    public async Task<bool> Run(int sessionId, string username, string password, string birthday) {
        try {
            log("Chrome 시작...");
            chrome.Start(sessionId, "https://www.roblox.com/CreateAccount");

            log("Chrome 창 대기...");
            if (!await chrome.WaitForWindow(30)) { log("Chrome 창을 찾지 못했습니다."); return false; }
            await Task.Delay(2000);
            chrome.Activate();

            // 페이지 로딩 대기
            log("페이지 로딩 대기...");
            for (int i = 0; i < 30; i++) {
                if (Cancelled()) return false;
                await Task.Delay(1000);
                var title = chrome.GetCurrentTitle();
                if (title.Contains("Roblox") || title.Contains("roblox")) break;
                if (i == 29) { log("페이지 로딩 실패"); return false; }
            }
            await Task.Delay(2000);

            // 생년월일 — JS로 직접 설정 (드롭다운 조작보다 안정적)
            log("생년월일 입력...");
            var parts = birthday.Split('-');
            var year = parts[0];
            var months = "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec".Split(' ');
            var month = months[int.Parse(parts[1]) - 1];
            var day = parts[2];

            await chrome.ExecJS($@"
                const set=(id,v)=>{{const el=document.getElementById(id);
                    if(!el)return;
                    Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype,'value').set.call(el,v);
                    el.dispatchEvent(new Event('input',{{bubbles:true}}));
                    el.dispatchEvent(new Event('change',{{bubbles:true}}));
                }};
                set('YearDropdown','{year}');
                set('MonthDropdown','{month}');
                set('DayDropdown','{day}');
            ");
            await Task.Delay(800);

            // 사용자 이름 — JS로 포커스 후 SendInput 타이핑
            log($"사용자 이름: {username}");
            await chrome.ExecJS("document.getElementById('signup-username')?.focus()");
            await Task.Delay(300);
            await chrome.TypeText(username, 70);
            await Task.Delay(500);

            // 비밀번호
            log("비밀번호 입력...");
            // Tab으로 비밀번호 필드로 이동하거나 JS로 포커스
            await chrome.ExecJS("document.getElementById('signup-password')?.focus()");
            await Task.Delay(300);
            await chrome.TypeText(password, 70);
            await Task.Delay(500);

            // 입력 확인
            log("입력값 확인...");
            var checkResult = await chrome.RunJS(
                "document.getElementById('signup-username')?.value?.length+','+document.getElementById('signup-password')?.value?.length");
            log($"확인 결과: {checkResult}");

            // 닉네임 에러 체크
            await Task.Delay(1000);
            var hasError = await chrome.RunJS(
                "document.body.innerText.includes('부적절')||document.body.innerText.includes('이미 사용')");
            if (hasError == "true") {
                log("닉네임 거부됨 — 여기서 중단. 다른 이름으로 다시 시도하세요.");
                return false;
            }

            // 가입 버튼 클릭 — JS로
            log("가입 버튼 클릭...");
            await chrome.ExecJS("document.getElementById('signup-button')?.click()");
            await Task.Delay(2000);

            // 약관 대기 및 처리
            log("약관 대기...");
            for (int w = 0; w < 30; w++) {
                if (Cancelled()) return false;
                await Task.Delay(1500);

                // 가입 완료 확인
                var title = chrome.GetCurrentTitle();
                if (!title.ToLower().Contains("roblox") || title.Contains("Home")) {
                    log("✓ 가입 성공!");
                    return true;
                }

                // 약관 처리
                var bodyCheck = await chrome.RunJS("document.body.innerText.replace(/\\s/g,'').includes('동의필요')");
                if (bodyCheck == "true") {
                    log("약관 동의 처리...");
                    await chrome.ExecJS(@"
                        (()=>{
                            const boxes=[...document.querySelectorAll('input[type=checkbox],[role=checkbox]')]
                                .filter(e=>!e.querySelector('input'));
                            if(boxes.length>=6){
                                for(let j=1;j<=4;j++){
                                    const box=boxes[j];
                                    const checked=box.matches('input')?box.checked:box.getAttribute('aria-checked')==='true';
                                    if(!checked)box.click();
                                }
                            }
                        })()
                    ");
                    await Task.Delay(1500);

                    // 동의 버튼 클릭
                    await chrome.ExecJS(@"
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
            }

            // 캡차 대기 — 사용자가 직접 풀기
            log("캡차 / 완료 대기...");
            for (int w = 0; w < 180; w++) { // 6분 대기
                if (Cancelled()) return false;
                await Task.Delay(2000);

                if (!chrome.IsAlive) { log("Chrome이 닫혔습니다."); return false; }

                // URL 변경으로 가입 완료 감지
                var urlCheck = await chrome.RunJS("!location.pathname.toLowerCase().includes('createaccount')");
                if (urlCheck == "true") {
                    log("✓ 가입 성공!");
                    return true;
                }

                // 캡차 감지
                var captchaCheck = await chrome.RunJS(@"
                    document.body.innerText.includes('자동 프로그램')||
                    document.body.innerText.includes('길게 누르')||
                    document.body.innerText.includes('Press and Hold')");
                if (captchaCheck == "true") {
                    if (w == 0 || w % 15 == 0) {
                        log("⚠ 캡차가 떴습니다! Chrome 창에서 직접 풀어주세요!");
                        System.Media.SystemSounds.Exclamation.Play();
                    }
                    continue;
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

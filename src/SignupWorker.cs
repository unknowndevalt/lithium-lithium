/// <summary>
/// 네이티브 Chrome으로 Roblox 가입을 처리.
/// JS 실행 없음 — 순수 Tab/방향키/SendInput/마우스 클릭만 사용.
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
            await Task.Delay(3000);
            chrome.Activate();

            // 페이지 로딩 대기 — 타이틀로 확인
            log("페이지 로딩 대기...");
            for (int i = 0; i < 30; i++) {
                if (Cancelled()) return false;
                await Task.Delay(1000);
                var title = chrome.GetCurrentTitle();
                if (title.Contains("Roblox") || title.Contains("roblox")) break;
                if (i == 29) { log("페이지 로딩 실패"); return false; }
            }
            await Task.Delay(2000);
            chrome.Activate();

            // === 생년월일 입력 (Tab으로 이동, 방향키로 선택) ===
            log("생년월일 입력...");
            var parts = birthday.Split('-');
            int yearVal = int.Parse(parts[0]);
            int monthVal = int.Parse(parts[1]);
            int dayVal = int.Parse(parts[2]);

            // 페이지에서 첫 번째 포커스 가능한 요소로 — Tab으로 년 드롭다운까지 이동
            // Roblox 가입 페이지: 년 드롭다운이 첫 번째 인터랙티브 요소
            // 페이지 body를 클릭해서 포커스 잡기
            var bounds = chrome.GetWindowBounds();
            int centerX = (bounds.Left + bounds.Right) / 2;
            int centerY = (bounds.Top + bounds.Bottom) / 2;

            // 년 드롭다운 클릭 (대략적 위치 — 로블록스 가입 폼 중앙 상단)
            // 먼저 body 아무데나 클릭해서 포커스
            await chrome.ClickAt(centerX, bounds.Top + 300);
            await Task.Delay(300);

            // Tab으로 년 드롭다운으로 이동
            chrome.PressTab();
            await Task.Delay(200);

            // 년 선택 — 드롭다운 열고 타이핑으로 선택
            chrome.PressKey(0x0D); // Enter로 드롭다운 열기
            await Task.Delay(300);
            // 현재 년도(2021)에서 타겟까지 아래로 이동
            int currentYear = DateTime.Now.Year;
            // 드롭다운은 위에서 아래로 최신→오래된 순서. 첫 항목은 빈칸, 그 다음이 현재-5년정도
            // 타이핑으로 선택이 가장 안정적
            await chrome.TypeText(yearVal.ToString(), 50);
            await Task.Delay(200);
            chrome.PressKey(0x0D); // Enter로 확정
            await Task.Delay(500);

            // 월 — Tab으로 이동
            chrome.PressTab();
            await Task.Delay(200);
            chrome.PressKey(0x0D);
            await Task.Delay(300);
            // 월 이름으로 타이핑 (한국어 로블록스에서 "1월", "2월" 등)
            var monthNames = new[] { "", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };
            await chrome.TypeText(monthNames[monthVal], 50);
            await Task.Delay(200);
            chrome.PressKey(0x0D);
            await Task.Delay(500);

            // 일 — Tab으로 이동
            chrome.PressTab();
            await Task.Delay(200);
            chrome.PressKey(0x0D);
            await Task.Delay(300);
            await chrome.TypeText(dayVal.ToString(), 50);
            await Task.Delay(200);
            chrome.PressKey(0x0D);
            await Task.Delay(500);

            // === 사용자 이름 ===
            log($"사용자 이름: {username}");
            // Tab으로 사용자 이름 필드로 이동
            chrome.PressTab();
            await Task.Delay(200);
            await chrome.TypeText(username, 60);
            await Task.Delay(500);

            // === 비밀번호 ===
            log("비밀번호 입력...");
            chrome.PressTab();
            await Task.Delay(200);
            await chrome.TypeText(password, 60);
            await Task.Delay(800);

            // === 가입 버튼 ===
            // Tab으로 성별 건너뛰고 가입 버튼까지
            log("가입 버튼으로 이동...");
            chrome.PressTab(); await Task.Delay(100); // 성별 남
            chrome.PressTab(); await Task.Delay(100); // 성별 여
            chrome.PressTab(); await Task.Delay(100); // 가입 버튼
            await Task.Delay(300);

            log("가입 버튼 클릭...");
            chrome.PressKey(0x0D); // Enter
            await Task.Delay(3000);

            // === 약관 대기 ===
            // 약관 창이 뜨면 Tab으로 체크박스 이동해서 Space로 체크
            log("약관 / 캡차 대기...");
            bool consentDone = false;
            for (int w = 0; w < 120; w++) { // 4분 대기
                if (Cancelled()) return false;
                await Task.Delay(2000);
                if (!chrome.IsAlive) { log("Chrome이 닫혔습니다."); return false; }

                var title = chrome.GetCurrentTitle();

                // 가입 완료 감지 — 타이틀이 바뀜
                if (title.Contains("Home") || title.Contains("홈") ||
                    (!title.Contains("Create") && !title.Contains("가입") && title.Contains("Roblox") && title.Length > 10)) {
                    log("✓ 가입 성공!");
                    return true;
                }

                // 캡차 알림 (사용자가 직접 화면을 보고 풀어야 함)
                if (!consentDone && w > 0 && w % 15 == 0) {
                    log("⚠ 약관이나 캡차가 떴을 수 있습니다. Chrome 창을 확인해주세요!");
                    System.Media.SystemSounds.Exclamation.Play();
                }
            }

            log("시간 초과. Chrome 창에서 결과를 확인하세요.");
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

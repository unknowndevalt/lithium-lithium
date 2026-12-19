using System.Security.Cryptography;
using System.Text.Json;

internal partial class Signup : Form {
    const string Url = "https://www.roblox.com/CreateAccount";
    readonly Button stopButton=new(){Text="중지",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,60,84)};
    readonly Button startButton=new(){Text="시작",FlatStyle=FlatStyle.Flat,BackColor=Color.Aquamarine,ForeColor=Color.FromArgb(18,26,40)};
    readonly NumericUpDown quantity=new(){Minimum=1,Maximum=10,Value=1,ReadOnly=true,TextAlign=HorizontalAlignment.Center};
    bool running, stopped, closing;
    readonly TextBox nameBox = new(), password = new() { UseSystemPasswordChar = true };
    readonly TextBox captchaKey = new() { PlaceholderText = "API 키 (비우면 수동 풀이)" };
    readonly ComboBox captchaService = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Label status = new() { Text="창 수를 정한 뒤 시작을 누르세요.", ForeColor=Color.Aquamarine };
    readonly TextBox logBox = new() { Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Vertical, BackColor=Color.FromArgb(12,18,30), ForeColor=Color.LightSteelBlue, Font=new Font("Consolas",9f) };
    readonly CaptchaSolver solver = new();

    static string Pick(string chars, int length) =>
        new string(Enumerable.Range(0,length).Select(_=>chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
    void Generate() {
        const string letters="ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz";
        const string digits="23456789";
        nameBox.Text="Play"+Pick(letters+digits,10);
        password.Text=Pick(letters+digits,18)+Pick(digits,1)+Pick("!@#$%",1);
    }
    readonly TextBox birthday = new() { PlaceholderText="YYYY-MM-DD", MaxLength=10 };
    readonly string dateFile;

    void Log(int session, string msg) {
        if(InvokeRequired){BeginInvoke(()=>Log(session,msg));return;}
        logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] #{session}: {msg}\r\n");
    }

    Signup(string storage=null) {
        dateFile=storage ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VxnqrSignup","birthday.dat");
        Text="VXNQR  |  Roblox 가입 도우미 v2";
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        Location=area.Location;
        Font=new Font("Malgun Gothic",11f);
        int unit=Font.Height;
        MinimumSize=new Size(Math.Min(area.Width,21*unit),Math.Min(area.Height,22*unit));
        ClientSize=new Size(Math.Min(area.Width-32,29*unit),Math.Min(area.Height-4*unit,42*unit));
        BackColor=Color.FromArgb(18,26,40);
        ForeColor=Color.White;
        var surface=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        var content=new Panel();
        Controls.Add(surface);
        surface.Controls.Add(content);
        var title=new Label{Text="VXNQR  /  MULTI",ForeColor=Color.Aquamarine,Font=new Font("Segoe UI",17,FontStyle.Bold)};
        var userLabel=new Label{Text="사용자 이름 (기본)"};
        var passLabel=new Label{Text="비밀번호"};
        var dateLabel=new Label{Text="생년월일 (연-월-일)"};
        var countLabel=new Label{Text="동시 가입 수 (1~10)",TextAlign=ContentAlignment.MiddleLeft};
        var captchaLabel=new Label{Text="캡차 API 키"};
        var serviceLabel=new Label{Text="캡차 서비스"};
        var logLabel=new Label{Text="진행 로그"};
        var note=new Label{Text="Chrome 창이 열리고 자동 입력됩니다. 캡차는 직접 풀거나 API 키를 입력하면 자동 처리됩니다. 세션마다 독립 프로필을 사용합니다.",ForeColor=Color.LightSteelBlue};
        var show=new CheckBox{Text="비밀번호 표시",AutoSize=true};
        show.CheckedChanged+=(_,_)=>password.UseSystemPasswordChar=!show.Checked;
        Button Secondary(string text)=>new Button{Text=text,BackColor=Color.FromArgb(44,60,84),FlatStyle=FlatStyle.Flat};
        var renew=Secondary("이름 다시 추천");
        renew.Click+=(_,_)=>Generate();
        var save=Secondary("날짜 저장");
        var clear=Secondary("저장 삭제");
        stopButton.Enabled=false;
        captchaService.Items.AddRange(new object[]{"CapSolver","2Captcha"});
        captchaService.SelectedIndex=0;
        content.Controls.AddRange(new Control[]{title,userLabel,nameBox,renew,passLabel,password,show,
            dateLabel,birthday,save,clear,captchaLabel,captchaKey,serviceLabel,captchaService,
            countLabel,quantity,startButton,stopButton,status,logLabel,logBox,note});
        foreach(var field in new Control[]{nameBox,password,birthday,quantity,captchaKey}){
            field.Font=new Font("Segoe UI",14f);
            field.BackColor=Color.FromArgb(243,247,255);
            field.ForeColor=Color.FromArgb(19,30,49);
        }
        captchaService.Font=new Font("Segoe UI",12f);
        captchaService.BackColor=Color.FromArgb(243,247,255);
        captchaService.ForeColor=Color.FromArgb(19,30,49);
        status.AutoSize=note.AutoSize=true;
        bool arranging=false;
        void Arrange(){
            if(arranging || surface.ClientSize.Width<=0)return;
            arranging=true;
            content.SuspendLayout();
            try {
                int u=Font.Height, gap=Math.Max(6,u/2), pad=u;
                int width=Math.Max(17*u,Math.Min(46*u,surface.ClientSize.Width-2*pad-SystemInformation.VerticalScrollBarWidth));
                int half=(width-gap)/2, y=0;
                void Row(Control c,int h,int after){c.SetBounds(0,y,width,h);y+=Math.Max(c.Height,h)+after;}
                void Pair(Control first,Control second,int h){
                    first.SetBounds(0,y,half,h);second.SetBounds(half+gap,y,width-half-gap,h);
                    y+=Math.Max(h,Math.Max(first.Height,second.Height))+gap;
                }
                Row(title,title.Font.Height+gap,gap);
                Row(userLabel,u+gap,0); Row(nameBox,nameBox.PreferredHeight,gap); Row(renew,2*u,gap);
                Row(passLabel,u+gap,0); Row(password,password.PreferredHeight,gap);
                show.Location=new Point(0,y);y+=show.PreferredSize.Height+gap;
                Row(dateLabel,u+gap,0); Row(birthday,birthday.PreferredHeight,gap);
                Pair(save,clear,2*u);
                Row(captchaLabel,u+gap,0); Row(captchaKey,captchaKey.PreferredHeight,gap);
                Pair(serviceLabel,captchaService,2*u);
                Pair(countLabel,quantity,2*u);
                Pair(startButton,stopButton,2*u+gap);
                foreach(var label in new[]{status,logLabel}){
                    label.MaximumSize=new Size(width,0);label.Location=new Point(0,y);
                    y+=label.GetPreferredSize(new Size(width,0)).Height+gap;
                }
                logBox.SetBounds(0,y,width,8*u); y+=8*u+gap;
                note.MaximumSize=new Size(width,0);note.Location=new Point(0,y);
                y+=note.GetPreferredSize(new Size(width,0)).Height+gap;
                content.Size=new Size(width,y);
                var scroll=surface.AutoScrollPosition;
                content.Location=new Point(Math.Max(pad,(surface.ClientSize.Width-width)/2)+scroll.X,pad+scroll.Y);
                surface.AutoScrollMinSize=new Size(width+2*pad,y+2*pad);
            } finally {content.ResumeLayout();arranging=false;}
        }
        surface.ClientSizeChanged+=(_,_)=>Arrange();
        DpiChanged+=(_,_)=>BeginInvoke((Action)Arrange);
        status.TextChanged+=(_,_)=>Arrange();
        Shown+=(_,_)=>Arrange();
        ResumeLayout(true);
        Arrange();
        save.Click+=(_,_)=>{if(SaveDate())status.Text="이 Windows 계정에 날짜를 저장했습니다.";};
        clear.Click+=(_,_)=>{
            try{File.Delete(dateFile);birthday.Clear();status.Text="저장된 생년월일을 삭제했습니다.";}
            catch(Exception ex){status.Text="삭제 실패\n"+ex.Message;}
        };
        Generate();
        stopButton.Click+=(_,_)=>{stopped=true;status.Text="중지 요청...";};
        startButton.Click+=async(_,_)=>{
            if(running||closing)return;
            running=true;stopped=false;
            startButton.Enabled=quantity.Enabled=false;
            stopButton.Enabled=true;
            logBox.Clear();
            try{await RunMultiSignup();}
            catch(Exception ex){status.Text="오류: "+ex.Message;}
            finally{running=false;if(!IsDisposed){stopButton.Enabled=false;startButton.Enabled=quantity.Enabled=true;}}
        };
    }

    async Task RunMultiSignup() {
        if(string.IsNullOrWhiteSpace(birthday.Text)||!ValidDate(birthday.Text)){status.Text="생년월일을 YYYY-MM-DD 형식으로 입력하세요.";return;}
        if(birthday.Text.Length>0&&!SaveDate())return;

        bool useSolver=solver.IsConfigured;
        if(useSolver){
            solver.ApiKey=captchaKey.Text.Trim();
            solver.Service=captchaService.SelectedIndex==0?"capsolver":"2captcha";
        }

        int count=(int)quantity.Value;
        status.Text=$"{count}개 세션 시작 중...";

        // 세션을 순차적으로 실행 (수동 캡차는 한 번에 하나씩)
        for(int i=0;i<count && !stopped;i++){
            int sid=i+1;
            var name=count==1?nameBox.Text.Trim():nameBox.Text.Trim()+Pick("abcdefghijklmnopqrstuvwxyz23456789",4);
            status.Text=$"세션 #{sid}/{count} 진행 중...";
            await RunSession(sid,name,password.Text,birthday.Text,useSolver);
            if(i<count-1 && !stopped) Generate(); // 다음 세션 이름 재생성
        }
        status.Text=stopped?"중지되었습니다.":"모든 세션 완료.";
    }

    async Task RunSession(int id, string username, string pass, string date, bool useSolver) {
        await using var chrome=new ChromeSession();
        chrome.Cancelled=()=>stopped||closing;
        try {
            Log(id,"Chrome 시작...");
            await chrome.Start(id);
            Log(id,"로블록스 가입 페이지 로딩...");
            await chrome.Navigate(Url);
            for(int w=0;w<30;w++){if(stopped)return;await Task.Delay(1000);if(await chrome.IsOnSignupPage())break;if(w==29){Log(id,"페이지 로딩 실패");return;}}

            Log(id,"생년월일 입력...");
            await chrome.SetDate(date);
            await Task.Delay(300);
            Log(id,$"사용자 이름: {username}");
            await chrome.TypeField("signup-username",username);
            await Task.Delay(500);
            Log(id,"비밀번호 입력...");
            await chrome.TypeField("signup-password",pass);
            await Task.Delay(500);

            // 입력값 검증
            var verify=await chrome.Eval("document.getElementById('signup-username')?.value?.length+','+document.getElementById('signup-password')?.value?.length");
            var lengths=JsonSerializer.Deserialize<string>(verify).Split(',');
            Log(id,$"입력 확인: 이름 {lengths[0]}자, 비밀번호 {lengths[1]}자");
            if(lengths[0]=="0"||lengths[1]=="0"){Log(id,"입력값이 비어있습니다. 다시 시도하세요.");return;}

            Log(id,"가입 버튼 클릭...");
            await chrome.ClickSignup();

            // 캡차 감지 — 최대 15초 반복 체크
            bool captchaFound=false;
            for(int cw=0;cw<15;cw++){
                if(stopped)return;
                await Task.Delay(1000);
                if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공! (캡차 없이)");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}
                if(await chrome.HasCaptcha()){captchaFound=true;break;}
                Log(id,$"캡차 확인 중... ({cw+1}/15)");
            }
            if(captchaFound){
                if(useSolver){
                    Log(id,"캡차 감지 — API 풀이 요청 중...");
                    var pk=await chrome.GetArkoseKey();
                    if(string.IsNullOrEmpty(pk))pk="A2A14B1D-1AF3-C791-9BBC-EE33CC7A0A6F";
                    var token=await solver.SolveArkose(pk,Url,()=>stopped||closing);
                    Log(id,"토큰 수신 — 주입...");
                    await chrome.InjectArkoseToken(token);
                    await Task.Delay(3000);
                } else {
                    // Chrome 완전 재시작 (디버깅 포트 없이) → 캡차 풀이 → 다시 디버깅 모드
                    Log(id,"⚠ 캡차 감지 — Chrome을 클린 모드로 재시작합니다.");
                    Log(id,"⚠ 잠시 후 Chrome이 다시 열립니다. 캡차를 직접 풀어주세요!");
                    BeginInvoke(()=>status.Text=$"#{id} 캡차 대기 — Chrome 창에서 직접 풀어주세요!");
                    System.Media.SystemSounds.Exclamation.Play();

                    await chrome.RestartClean();

                    // 사용자가 캡차를 풀 때까지 대기 (최대 5분)
                    Log(id,"Chrome 창에서 '길게 누르기'를 풀어주세요. 최대 5분 대기.");
                    for(int w=0;w<300;w++){
                        if(stopped||closing)return;
                        await Task.Delay(1000);
                        if(!chrome.IsChromeAlive){Log(id,"Chrome이 닫혔습니다.");return;}
                    }

                    // 디버깅 모드로 재시작하고 CDP 연결
                    Log(id,"CDP 재연결 중...");
                    await chrome.RestartWithDebug();
                    await Task.Delay(2000);

                    // 현재 페이지 확인
                    if(await chrome.IsSignupComplete()){
                        Log(id,"✓ 가입 성공!");
                        BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");
                        return;
                    }
                    if(await chrome.HasCaptcha()){
                        Log(id,"캡차가 아직 풀리지 않았습니다.");
                        return;
                    }
                    Log(id,"캡차 통과!");
                }
            }

            // 약관
            for(int w=0;w<20;w++){
                if(stopped)return;
                await Task.Delay(1000);
                if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공!");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}
                var body=await chrome.Eval("document.body.innerText.replace(/\\s/g,'')");
                if(JsonSerializer.Deserialize<string>(body).Contains("동의필요")){
                    Log(id,"약관 동의 처리...");
                    await chrome.HandleConsent();
                    Log(id,"약관 완료.");
                    break;
                }
            }

            // 약관 후 캡차 or 완료 대기
            for(int w=0;w<30;w++){
                if(stopped)return;
                await Task.Delay(2000);
                if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공!");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}
                if(await chrome.HasCaptcha()){
                    Log(id,"⚠ 약관 후 캡차 감지!");
                    if(useSolver){
                        var pk2=await chrome.GetArkoseKey();
                        if(string.IsNullOrEmpty(pk2))pk2="A2A14B1D-1AF3-C791-9BBC-EE33CC7A0A6F";
                        var token2=await solver.SolveArkose(pk2,Url,()=>stopped||closing);
                        await chrome.InjectArkoseToken(token2);
                        await Task.Delay(3000);
                    } else {
                        Log(id,"⚠ Chrome을 클린 모드로 재시작. 캡차를 풀어주세요!");
                        BeginInvoke(()=>status.Text=$"#{id} 캡차 대기 — Chrome 창에서 풀어주세요!");
                        System.Media.SystemSounds.Exclamation.Play();
                        await chrome.RestartClean();
                        Log(id,"Chrome 창에서 캡차를 풀어주세요. 최대 5분 대기.");
                        for(int cw=0;cw<300;cw++){
                            if(stopped||closing)return;
                            await Task.Delay(1000);
                            if(!chrome.IsChromeAlive){Log(id,"Chrome이 닫혔습니다.");return;}
                        }
                        Log(id,"CDP 재연결 중...");
                        await chrome.RestartWithDebug();
                        await Task.Delay(2000);
                        if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공!");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}
                    }
                    break;
                }
            }
            // 최종
            for(int fw=0;fw<10;fw++){
                if(stopped)return;
                await Task.Delay(2000);
                if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공!");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}
            }
            Log(id,"결과 확인 불가. 페이지 상태를 확인하세요.");
        }catch(OperationCanceledException){Log(id,"중지됨.");}
        catch(Exception ex){Log(id,$"오류: {ex.Message}");}
    }

    protected override void OnShown(EventArgs e){base.OnShown(e);try{LoadDate();}catch(Exception ex){MessageBox.Show(this,"생년월일 복원 실패\n"+ex.Message);}}
    protected override void OnFormClosing(FormClosingEventArgs e){base.OnFormClosing(e);closing=true;stopped=true;}

    [STAThread]
    static void Main(){
        ApplicationConfiguration.Initialize();
        Application.Run(new Signup());
    }
}

using System.Security.Cryptography;
using System.Text.Json;

internal partial class Signup : Form {
    const string Url = "https://www.roblox.com/CreateAccount";
    readonly Button stopButton=new(){Text="중지",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,60,84)};
    readonly Button startButton=new(){Text="시작",FlatStyle=FlatStyle.Flat,BackColor=Color.Aquamarine,ForeColor=Color.FromArgb(18,26,40)};
    readonly NumericUpDown quantity=new(){Minimum=1,Maximum=10,Value=1,ReadOnly=true,TextAlign=HorizontalAlignment.Center};
    bool running, stopped, closing;
    readonly TextBox nameBox = new(), password = new() { UseSystemPasswordChar = true };
    readonly TextBox captchaKey = new() { PlaceholderText = "캡차 API 키 (필수)" };
    readonly ComboBox captchaService = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Label status = new() { Text="시작을 누르세요.", ForeColor=Color.Aquamarine };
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
        Text="VXNQR  |  Roblox 가입 도우미 v4";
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
        var title=new Label{Text="VXNQR  /  AUTO v4",ForeColor=Color.Aquamarine,Font=new Font("Segoe UI",17,FontStyle.Bold)};
        var userLabel=new Label{Text="사용자 이름"};
        var passLabel=new Label{Text="비밀번호"};
        var dateLabel=new Label{Text="생년월일 (연-월-일)"};
        var countLabel=new Label{Text="동시 가입 수 (1~10)",TextAlign=ContentAlignment.MiddleLeft};
        var captchaLabel=new Label{Text="캡차 API 키"};
        var serviceLabel=new Label{Text="캡차 서비스"};
        var logLabel=new Label{Text="진행 로그"};
        var note=new Label{Text="Chrome 헤드리스로 실행. 화면에 창 없이 백그라운드 가입. 캡차는 외부 서비스가 자동 처리합니다.",ForeColor=Color.LightSteelBlue};
        var show=new CheckBox{Text="비밀번호 표시",AutoSize=true};
        show.CheckedChanged+=(_,_)=>password.UseSystemPasswordChar=!show.Checked;
        Button Secondary(string text)=>new Button{Text=text,BackColor=Color.FromArgb(44,60,84),FlatStyle=FlatStyle.Flat};
        var renew=Secondary("이름 다시 추천");
        renew.Click+=(_,_)=>Generate();
        var save=Secondary("날짜 저장");
        var clear=Secondary("저장 삭제");
        stopButton.Enabled=false;
        captchaService.Items.AddRange(new object[]{"Capzy ($0.10 무료)","CapSolver","2Captcha"});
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
            arranging=true;content.SuspendLayout();
            try {
                int u=Font.Height, gap=Math.Max(6,u/2), pad=u;
                int width=Math.Max(17*u,Math.Min(46*u,surface.ClientSize.Width-2*pad-SystemInformation.VerticalScrollBarWidth));
                int half=(width-gap)/2, y=0;
                void Row(Control c,int h,int after){c.SetBounds(0,y,width,h);y+=Math.Max(c.Height,h)+after;}
                void Pair(Control a,Control b,int h){a.SetBounds(0,y,half,h);b.SetBounds(half+gap,y,width-half-gap,h);y+=Math.Max(h,Math.Max(a.Height,b.Height))+gap;}
                Row(title,title.Font.Height+gap,gap);
                Row(userLabel,u+gap,0);Row(nameBox,nameBox.PreferredHeight,gap);Row(renew,2*u,gap);
                Row(passLabel,u+gap,0);Row(password,password.PreferredHeight,gap);
                show.Location=new Point(0,y);y+=show.PreferredSize.Height+gap;
                Row(dateLabel,u+gap,0);Row(birthday,birthday.PreferredHeight,gap);
                Pair(save,clear,2*u);
                Row(captchaLabel,u+gap,0);Row(captchaKey,captchaKey.PreferredHeight,gap);
                Pair(serviceLabel,captchaService,2*u);
                Pair(countLabel,quantity,2*u);
                Pair(startButton,stopButton,2*u+gap);
                foreach(var label in new[]{status,logLabel}){label.MaximumSize=new Size(width,0);label.Location=new Point(0,y);y+=label.GetPreferredSize(new Size(width,0)).Height+gap;}
                logBox.SetBounds(0,y,width,8*u);y+=8*u+gap;
                note.MaximumSize=new Size(width,0);note.Location=new Point(0,y);y+=note.GetPreferredSize(new Size(width,0)).Height+gap;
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
        ResumeLayout(true);Arrange();
        save.Click+=(_,_)=>{if(SaveDate())status.Text="날짜 저장 완료.";};
        clear.Click+=(_,_)=>{try{File.Delete(dateFile);birthday.Clear();status.Text="저장 삭제 완료.";}catch(Exception ex){status.Text="삭제 실패\n"+ex.Message;}};
        Generate();
        stopButton.Click+=(_,_)=>{stopped=true;status.Text="중지 요청...";};
        startButton.Click+=async(_,_)=>{
            if(running||closing)return;
            running=true;stopped=false;
            startButton.Enabled=quantity.Enabled=false;
            stopButton.Enabled=true;logBox.Clear();
            try{await RunAll();}catch(Exception ex){status.Text="오류: "+ex.Message;}
            finally{running=false;if(!IsDisposed){stopButton.Enabled=false;startButton.Enabled=quantity.Enabled=true;}}
        };
    }

    async Task RunAll() {
        if(string.IsNullOrWhiteSpace(birthday.Text)||!ValidDate(birthday.Text)){status.Text="생년월일을 확인하세요.";return;}
        if(birthday.Text.Length>0&&!SaveDate())return;
        solver.ApiKey=captchaKey.Text.Trim();
        solver.Service=captchaService.SelectedIndex switch {0=>"capzy",1=>"capsolver",_=>"2captcha"};
        if(!solver.IsConfigured){status.Text="캡차 API 키를 입력하세요.";return;}
        int count=(int)quantity.Value;
        status.Text=$"{count}개 세션 시작 중...";
        var tasks=new Task[count];
        for(int i=0;i<count;i++){
            int sid=i+1;
            var name=count==1?nameBox.Text.Trim():nameBox.Text.Trim()+Pick("abcdefghijklmnopqrstuvwxyz23456789",4);
            tasks[i]=RunSession(sid,name,password.Text,birthday.Text);
        }
        await Task.WhenAll(tasks);
        status.Text=stopped?"중지됨.":"모든 세션 완료.";
    }

    async Task RunSession(int id, string username, string pass, string date) {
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

            // 닉네임 입력 + 재시도
            for(int nameRetry=0;nameRetry<3;nameRetry++){
                Log(id,$"사용자 이름: {username}");
                if(nameRetry>0) await chrome.ClearField("signup-username");
                await chrome.TypeField("signup-username",username);
                await Task.Delay(800);
                if(await chrome.HasUsernameError()){
                    username="Play"+Pick("abcdefghijklmnopqrstuvwxyz23456789",12);
                    Log(id,"닉네임 거부 — 재시도...");
                } else break;
            }

            Log(id,"비밀번호 입력...");
            await chrome.TypeField("signup-password",pass);
            await Task.Delay(500);

            // 가입 전 스크린샷
            try {
                var ssDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),"VxnqrScreenshots");
                Directory.CreateDirectory(ssDir);
                await chrome.Screenshot(Path.Combine(ssDir,$"before_{id}.png"));
                Log(id,"스크린샷: 바탕화면/VxnqrScreenshots/before_"+id+".png");
            } catch(Exception ex){Log(id,$"스크린샷 실패: {ex.Message}");}

            Log(id,"가입 버튼 클릭...");
            await chrome.ClickSignup();
            await Task.Delay(5000);

            // 가입 후 스크린샷
            try {
                var ssDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),"VxnqrScreenshots");
                await chrome.Screenshot(Path.Combine(ssDir,$"after_{id}.png"));
                Log(id,"스크린샷: 바탕화면/VxnqrScreenshots/after_"+id+".png");
            } catch {}

            // 약관 + 캡차 통합 처리
            for(int w=0;w<40;w++){
                if(stopped)return;
                await Task.Delay(2000);
                if(await chrome.IsSignupComplete()){Log(id,"✓ 가입 성공!");BeginInvoke(()=>status.Text=$"#{id} 성공: {username}");return;}

                // 현재 상태 로그
                try {
                    var pageTitle=await chrome.Eval("document.title");
                    var pageUrl=await chrome.Eval("location.pathname");
                    if(w%5==0) Log(id,$"대기 중... 타이틀={JsonSerializer.Deserialize<string>(pageTitle)} 경로={JsonSerializer.Deserialize<string>(pageUrl)}");
                } catch {}

                // 캡차 체크
                if(await chrome.HasCaptcha()){
                    Log(id,"캡차 감지 — 풀이 요청 중...");
                    var pk=await chrome.GetArkoseKey();
                    if(string.IsNullOrEmpty(pk))pk="A2A14B1D-1AF3-C791-9BBC-EE33CC7A0A6F";
                    Log(id,$"Arkose 키: {pk[..Math.Min(8,pk.Length)]}... 풀이 대기...");
                    try {
                        var token=await solver.SolveArkose(pk,Url,()=>stopped||closing);
                        Log(id,"토큰 수신 — 주입...");
                        await chrome.InjectArkoseToken(token);
                        await Task.Delay(3000);
                    } catch(Exception ex) {
                        Log(id,$"캡차 풀이 실패: {ex.Message}");
                        return;
                    }
                    continue;
                }

                // 약관 체크
                try {
                    var body=await chrome.Eval("document.body.innerText.replace(/\\s/g,'')");
                    if(JsonSerializer.Deserialize<string>(body).Contains("동의필요")){
                        Log(id,"약관 동의 처리...");
                        await chrome.HandleConsent();
                        Log(id,"약관 완료.");
                        continue;
                    }
                } catch {}
            }

            Log(id,"결과 확인 불가.");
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

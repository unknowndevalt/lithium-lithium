
using System.Security.Cryptography;
using System.Text.Json;
using System.Reflection;

internal partial class Signup : Form {
    const string Url = "https://www.roblox.com/CreateAccount";
    readonly EdgeSession web=new();
    readonly Button stopButton=new(){Text="중지",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,60,84)};
    readonly Button startButton=new(){Text="시작",FlatStyle=FlatStyle.Flat,BackColor=Color.Aquamarine,ForeColor=Color.FromArgb(18,26,40)};
    readonly NumericUpDown quantity=new(){Minimum=1,Maximum=10,Value=1,ReadOnly=true,TextAlign=HorizontalAlignment.Center};
    bool running;
    bool stopped,closing,canClose;
    readonly TextBox nameBox = new(), password = new() { UseSystemPasswordChar = true };
    readonly Label status = new() { Text="창 수를 정한 뒤 시작을 누르세요.", ForeColor=Color.Aquamarine };
    readonly string script, submitScript, typeScript;
    int page;
    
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
    Signup(string storage=null) {
        dateFile=storage ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VxnqrSignup","birthday.dat");
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("SignupHelper.fill.js"));
        script=reader.ReadToEnd();
        using var typingReader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("SignupHelper.type.js"));
        typeScript=typingReader.ReadToEnd();
        using var submitReader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("SignupHelper.submit.js"));
        submitScript=submitReader.ReadToEnd();
        Text="VXNQR  |  Roblox 가입 도우미";
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        Location=area.Location;
        Font=new Font("Malgun Gothic",11f);
        int unit=Font.Height;
        MinimumSize=new Size(Math.Min(area.Width,21*unit),Math.Min(area.Height,19*unit));
        ClientSize=new Size(Math.Min(area.Width-32,29*unit),Math.Min(area.Height-4*unit,35*unit));
        BackColor=Color.FromArgb(18,26,40);
        ForeColor=Color.White;
        var surface=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        var content=new Panel();
        Controls.Add(surface);
        surface.Controls.Add(content);
        var title=new Label{Text="VXNQR  /  TEST",ForeColor=Color.Aquamarine,Font=new Font("Segoe UI",17,FontStyle.Bold)};
        var userLabel=new Label{Text="사용자 이름"};
        var passLabel=new Label{Text="비밀번호"};
        var dateLabel=new Label{Text="생년월일 (연-월-일)"};
        var countLabel=new Label{Text="Edge 창 수 (1~10)",TextAlign=ContentAlignment.MiddleLeft};
        var note=new Label{Text="첫 창에서만 자동 입력과 가입을 진행합니다. 나머지는 수동 입력용입니다. 앱을 닫으면 전용 창도 닫힙니다.",ForeColor=Color.LightSteelBlue};
        var show=new CheckBox{Text="비밀번호 표시",AutoSize=true};
        show.CheckedChanged+=(_,_)=>password.UseSystemPasswordChar=!show.Checked;
        Button Secondary(string text)=>new Button{Text=text,BackColor=Color.FromArgb(44,60,84),FlatStyle=FlatStyle.Flat};
        var renew=Secondary("이름 다시 추천");
        renew.Click+=(_,_)=>nameBox.Text="Play"+Pick("abcdefghijklmnopqrstuvwxyz23456789",10);
        var save=Secondary("날짜 저장");
        var clear=Secondary("저장 삭제");
        stopButton.Enabled=false;
        content.Controls.AddRange(new Control[]{title,userLabel,nameBox,renew,passLabel,password,show,dateLabel,birthday,save,clear,countLabel,quantity,startButton,stopButton,status,note});
        foreach(var field in new Control[]{nameBox,password,birthday,quantity}){
            field.Font=new Font("Segoe UI",14f);
            field.BackColor=Color.FromArgb(243,247,255);
            field.ForeColor=Color.FromArgb(19,30,49);
        }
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
                void Row(Control c,int h,int after){
                    c.SetBounds(0,y,width,h);
                    y+=Math.Max(c.Height,h)+after;
                }
                void Pair(Control first,Control second,int h){
                    first.SetBounds(0,y,half,h);
                    second.SetBounds(half+gap,y,width-half-gap,h);
                    y+=Math.Max(h,Math.Max(first.Height,second.Height))+gap;
                }
                Row(title,title.Font.Height+gap,gap);
                Row(userLabel,u+gap,0);
                Row(nameBox,nameBox.PreferredHeight,gap);
                Row(renew,2*u,gap);
                Row(passLabel,u+gap,0);
                Row(password,password.PreferredHeight,gap);
                show.Location=new Point(0,y);
                y+=show.PreferredSize.Height+gap;
                Row(dateLabel,u+gap,0);
                Row(birthday,birthday.PreferredHeight,gap);
                Pair(save,clear,2*u);
                Pair(countLabel,quantity,2*u);
                Pair(startButton,stopButton,2*u+gap);
                foreach(var label in new[]{status,note}){
                    label.MaximumSize=new Size(width,0);
                    label.Location=new Point(0,y);
                    y+=label.GetPreferredSize(new Size(width,0)).Height+gap;
                }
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
            try { File.Delete(dateFile); birthday.Clear();status.Text="저장된 생년월일을 삭제했습니다."; }
            catch(Exception ex){status.Text="삭제 실패\n"+ex.Message;}
        };
        Generate();
        stopButton.Click+=(_,_)=>StopAutomation();
        startButton.Click+=async (_,_)=>{
            if(running || closing)return;
            running=true;stopped=false;
            startButton.Enabled=quantity.Enabled=false;
            stopButton.Enabled=true;
            status.Text=$"Edge 창 {quantity.Value}개를 여는 중입니다.";
            try {await OpenEdge();}
            finally {
                running=false;
                if(!IsDisposed){
                    stopButton.Enabled=false;
                    startButton.Enabled=quantity.Enabled=true;
                }
            }
        };
        web.Cancelled=()=>stopped || closing;
        web.Navigated+=()=>Interlocked.Increment(ref page);
        web.Closed+=()=>{
            if(IsHandleCreated && !IsDisposed)BeginInvoke((Action)(()=>{
                StopAutomation();
                status.Text="Edge 창을 닫았습니다.";
            }));
        };
    }
    async Task StartAutomation() {
            if(stopped || closing)return;
            status.Text="사용자 이름과 비밀번호를 입력하고 있습니다.";
            int current=page;
            try {
                if(await web.ExecuteScriptAsync("location.origin==='https://www.roblox.com' && document.body.innerText.replace(/\\s/g,'').includes('동의필요')")=="true"){
                    status.Text="열려 있는 약관 창에서 필수 항목만 확인합니다.";
                    await FinishSignup(current,true);
                    return;
                }
                if(current!=page)return;
                if(string.IsNullOrWhiteSpace(nameBox.Text)||password.Text.Length==0){status.Text="두 항목을 모두 입력하세요.";return;}
                if(birthday.Text.Length>0 && !SaveDate())return;
                var outcome=await RunFill();
                if(current!=page)return;
                if(outcome!="ready"){status.Text=outcome;return;}
                status.Text="약관과 가입 버튼을 확인하고 있습니다.";
                await FinishSignup(current);
            } catch(Exception ex){status.Text=ex is OperationCanceledException ? "중지했습니다. Edge 창과 입력 위치를 확인하세요." : "Edge 작업 중단: "+ex.GetType().Name;}
            finally {if(!IsDisposed){stopButton.Enabled=false;if(stopped)status.Text="자동 입력을 중지했습니다.";}}
    }
    void StopAutomation() {
        stopped=true;
        status.Text="중지했습니다.";
        Interlocked.Increment(ref page);
        status.Text="자동 입력을 중지합니다.";
    }
    async Task FinishSignup(int current,bool consentOnly=false) {
        bool clicked=false;
        string result="";
        for(int i=0;i<30;i++) {
            await Task.Delay(1000);
            if(IsDisposed || stopped)return;
            bool allowSignup=current==page && !clicked && !consentOnly;
            if(current!=page && !clicked)return;
            var json=await web.ExecuteScriptAsync("("+submitScript+")("+(allowSignup?"true":"false")+",true)");
            if(json is "\"clicked\"" or "\"required\"" or "\"agreed\"")await web.ClickTarget();
            result=JsonSerializer.Deserialize<string>(json);
            if(consentOnly && result=="duplicate"){status.Text="약관 창이 닫혔습니다. 화면에서 결과를 확인하세요.";return;}
            if(result=="agreed"){status.Text="필수 4개와 선택 해제를 확인한 뒤 동의를 눌렀습니다. 가입 결과를 확인하세요.";return;}
            if(result=="clicked"){
                clicked=true;
                status.Text="가입 버튼을 눌렀습니다. 약관 창을 기다립니다.";
            }
            if(result=="required")status.Text="필수 항목을 하나씩 선택하고 있습니다.";
            if(result is "wrongPage" or "optional" or "incomplete" or "blocked" or null)break;
        }
        status.Text=result switch {
            "optional"=>"선택 약관이 체크되어 동의를 중단했습니다. 직접 해제하세요.",
            "review" or "waiting" or "required"=>"필수 항목이나 동의 버튼을 확인하지 못했습니다. 화면을 확인하세요.",
            "incomplete"=>"생년월일 등 필수 항목을 확인하세요.",
            _ when clicked=>"가입 버튼을 눌렀습니다. 약관과 인증 결과를 확인하세요.",
            _=>"가입 요청을 확인할 수 없습니다. 화면의 입력 오류를 확인하세요."
        };
    }
    string typingError="";
    async Task<bool> TypeField(string id,string text,int start,string operation) {
        if(operation==typeScript)await web.FocusInput(id);
        int rate=Random.Shared.Next(250,351);
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var label=id=="signup-password"?"비밀번호":"사용자 이름";
        string prefix="";
        int index=0;
        foreach(var rune in text.EnumerateRunes()){
            int wait=(int)Math.Round(++index*60000.0/rate-timer.Elapsed.TotalMilliseconds);
            await Task.Delay(Math.Max(165,wait));
            var ch=rune.ToString();
            var args=JsonSerializer.Serialize(new object[]{id,prefix,ch,prefix.Length+ch.Length==text.Length});
            for(int attempt=0;;attempt++){
                if(IsDisposed || start!=page){typingError="화면이 변경되었습니다.";return false;}
                var result=operation==typeScript ? await web.Key(id,prefix,ch,prefix.Length+ch.Length==text.Length) : JsonSerializer.Deserialize<string>(await web.ExecuteScriptAsync("("+operation+")(..."+args+")"));
                if(result=="ok")break;
                if(result=="wait" && attempt<12){
                    timer.Stop();
                    await Task.Delay(250);
                    timer.Start();
                    continue;
                }
                var reason=result switch {
                    "limit"=>"입력란의 길이 제한을 확인하세요.",
                    "changed"=>"기존 값과 달라 덮어쓰지 않았습니다.",
                    "wait"=>"입력란이 준비되지 않았습니다.",
                    _=>"가입 화면을 확인하세요."
                };
                typingError=$"{label} {index}번째 글자에서 중단했습니다. {reason}";
                return false;
            }
            prefix+=ch;
        }
        return true;
    }
    async Task<string> SetDate(string operation,string date,int start) {
        var js="("+operation+")(null,null,"+JsonSerializer.Serialize(date)+",true)";
        for(int step=0;step<4;step++){
            if(IsDisposed || start!=page)return "화면이 변경되었습니다.";
            var value=JsonSerializer.Deserialize<string>(await web.ExecuteScriptAsync(js));
            if(value!="date")return value ?? "입력 결과를 확인할 수 없습니다.";
            await web.ChooseDate();
            status.Text="생년월일을 선택하고 있습니다.";
            await Task.Delay(900);
        }
        return "생년월일을 확인할 수 없어 중단했습니다.";
    }
    async Task<string> RunFill() {
        int start=page;
        var name=nameBox.Text.Trim();
        var secret=password.Text;
        var value=await SetDate(script,birthday.Text,start);
        if(value!="typing")return value;
        status.Text="사용자 이름을 입력하고 있습니다.";
        if(!await TypeField("signup-username",name,start,typeScript))return typingError;
        await Task.Delay(700);
        status.Text="비밀번호를 입력하고 있습니다.";
        if(!await TypeField("signup-password",secret,start,typeScript))return typingError;
        await Task.Delay(600);
        if(IsDisposed || start!=page)return "화면이 변경되었습니다.";
        var args=JsonSerializer.Serialize(new[]{name,secret});
        var verify="(([n,p])=>document.getElementById('signup-username')?.value===n && document.getElementById('signup-password')?.value===p)("+args+")";
        if(await web.ExecuteScriptAsync(verify)!="true")return "최종 입력값이 일치하지 않아 가입 요청을 중단했습니다.";
        return "ready";
    }
    async Task OpenEdge() {
        try {
            var area=Screen.FromControl(this).WorkingArea;
            if(web.Open){
                status.Text="기존 전용 창을 모두 닫고 다시 시작하세요.";
                return;
            }
            if(await web.AnyWindows()){
                status.Text="수동 입력 창을 닫은 뒤 다시 시작하세요.";
                return;
            }
            await web.Start(false,Math.Clamp(Right,area.Left,Math.Max(area.Left,area.Right-500)),area.Top,500,Math.Min(620,area.Height));
            if(closing){await web.Close();return;}
            if(stopped)return;
            await web.OpenManualWindows((int)quantity.Value,Url);
            if(stopped || closing)return;
            await web.Navigate(Url);
            if(stopped || closing)return;
            await web.ActivateFirst();
            for(int attempt=0;attempt<60 && !stopped;attempt++){
                await Task.Delay(500);
                if(await web.ExecuteScriptAsync("!!document.getElementById('signup-password')")== "true"){
                    status.Text="첫 Edge 창을 클릭해 활성화하세요.";
                    if(!await web.WaitForFocus()){status.Text="첫 Edge 창이 활성화되지 않아 중단했습니다.";return;}
                    status.Text="3초 후 시작합니다. Edge 창을 유지하세요.";
                    await Task.Delay(3000);
                    await StartAutomation();
                    return;
                }
            }
            status.Text=stopped?"중지했습니다.":"Edge에서 가입 양식을 찾지 못했습니다.";
        } catch(Exception ex){
            if(!closing)status.Text=stopped?"중지했습니다.":"Edge 창을 열지 못했습니다. "+ex.GetType().Name;
        }
    }
    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        try { LoadDate(); }
        catch(Exception ex){MessageBox.Show(this,"생년월일 복원 실패\n"+ex.Message);}
    }
    protected override async void OnFormClosing(FormClosingEventArgs e) {
        base.OnFormClosing(e);
        if(closing){e.Cancel=!canClose;return;}
        e.Cancel=true;
        closing=true;stopped=true;page++;Enabled=false;
        try {await web.Close();}
        catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.GetType().Name);}
        finally {canClose=true;BeginInvoke((Action)Close);}
    }
    [STAThread]
    static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        if(args.SequenceEqual(new[]{"--input-test"})) { SmokeTest(true); return; }
        if(args.SequenceEqual(new[]{"--self-test"})) { SmokeTest(); return; }
        Application.Run(new Signup());
    }
}
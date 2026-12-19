using System.Security.Cryptography;
using System.Text.Json;

internal partial class Signup : Form {
    const string Url = "https://www.roblox.com/CreateAccount";
    readonly Button stopButton=new(){Text="중지",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(44,60,84)};
    readonly Button startButton=new(){Text="시작",FlatStyle=FlatStyle.Flat,BackColor=Color.Aquamarine,ForeColor=Color.FromArgb(18,26,40)};
    readonly NumericUpDown quantity=new(){Minimum=1,Maximum=10,Value=1,ReadOnly=true,TextAlign=HorizontalAlignment.Center};
    bool running, stopped, closing;
    readonly TextBox nameBox = new(), password = new() { UseSystemPasswordChar = true };
    readonly Label status = new() { Text="시작을 누르세요.", ForeColor=Color.Aquamarine };
    readonly TextBox logBox = new() { Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Vertical, BackColor=Color.FromArgb(12,18,30), ForeColor=Color.LightSteelBlue, Font=new Font("Consolas",9f) };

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
        Text="VXNQR  |  Roblox 가입 도우미 v3 (네이티브)";
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        Location=area.Location;
        Font=new Font("Malgun Gothic",11f);
        int unit=Font.Height;
        MinimumSize=new Size(Math.Min(area.Width,21*unit),Math.Min(area.Height,20*unit));
        ClientSize=new Size(Math.Min(area.Width-32,29*unit),Math.Min(area.Height-4*unit,38*unit));
        BackColor=Color.FromArgb(18,26,40);
        ForeColor=Color.White;
        var surface=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        var content=new Panel();
        Controls.Add(surface);
        surface.Controls.Add(content);
        var title=new Label{Text="VXNQR  /  NATIVE v3",ForeColor=Color.Aquamarine,Font=new Font("Segoe UI",17,FontStyle.Bold)};
        var userLabel=new Label{Text="사용자 이름"};
        var passLabel=new Label{Text="비밀번호"};
        var dateLabel=new Label{Text="생년월일 (연-월-일)"};
        var countLabel=new Label{Text="가입 횟수 (1~10)",TextAlign=ContentAlignment.MiddleLeft};
        var logLabel=new Label{Text="진행 로그"};
        var note=new Label{Text="CDP/DevTools 없이 일반 Chrome으로 실행합니다. 캡차는 직접 풀어주세요. Chrome 창이 열려있어야 합니다.",ForeColor=Color.LightSteelBlue};
        var show=new CheckBox{Text="비밀번호 표시",AutoSize=true};
        show.CheckedChanged+=(_,_)=>password.UseSystemPasswordChar=!show.Checked;
        Button Secondary(string text)=>new Button{Text=text,BackColor=Color.FromArgb(44,60,84),FlatStyle=FlatStyle.Flat};
        var renew=Secondary("이름 다시 추천");
        renew.Click+=(_,_)=>Generate();
        var save=Secondary("날짜 저장");
        var clear=Secondary("저장 삭제");
        stopButton.Enabled=false;
        content.Controls.AddRange(new Control[]{title,userLabel,nameBox,renew,passLabel,password,show,
            dateLabel,birthday,save,clear,countLabel,quantity,startButton,stopButton,status,logLabel,logBox,note});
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
                Pair(countLabel,quantity,2*u);
                Pair(startButton,stopButton,2*u+gap);
                foreach(var label in new[]{status,logLabel}){
                    label.MaximumSize=new Size(width,0);label.Location=new Point(0,y);
                    y+=label.GetPreferredSize(new Size(width,0)).Height+gap;
                }
                logBox.SetBounds(0,y,width,10*u); y+=10*u+gap;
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
        save.Click+=(_,_)=>{if(SaveDate())status.Text="날짜 저장 완료.";};
        clear.Click+=(_,_)=>{
            try{File.Delete(dateFile);birthday.Clear();status.Text="저장 삭제 완료.";}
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
            try{await RunAll();}
            catch(Exception ex){status.Text="오류: "+ex.Message;}
            finally{running=false;if(!IsDisposed){stopButton.Enabled=false;startButton.Enabled=quantity.Enabled=true;}}
        };
    }

    async Task RunAll() {
        if(string.IsNullOrWhiteSpace(birthday.Text)||!ValidDate(birthday.Text)){status.Text="생년월일을 확인하세요.";return;}
        if(birthday.Text.Length>0&&!SaveDate())return;
        int count=(int)quantity.Value;
        status.Text=$"{count}회 가입 시작...";

        for(int i=0;i<count && !stopped;i++){
            int sid=i+1;
            if(i>0) Generate();
            var name=nameBox.Text.Trim();
            var pass=password.Text;
            var date=birthday.Text;

            status.Text=$"세션 #{sid}/{count} 진행 중...";
            var worker=new SignupWorker(msg=>Log(sid,msg));
            worker.Cancelled=()=>stopped||closing;
            var success=await worker.Run(sid,name,pass,date);
            worker.Dispose();

            if(success) Log(sid,$"✓ 완료: {name}");
            else Log(sid,"✗ 실패");

            if(i<count-1 && !stopped) await Task.Delay(2000);
        }
        status.Text=stopped?"중지됨.":"모든 가입 완료.";
    }

    protected override void OnShown(EventArgs e){base.OnShown(e);try{LoadDate();}catch(Exception ex){MessageBox.Show(this,"생년월일 복원 실패\n"+ex.Message);}}
    protected override void OnFormClosing(FormClosingEventArgs e){base.OnFormClosing(e);closing=true;stopped=true;}

    [STAThread]
    static void Main(){
        ApplicationConfiguration.Initialize();
        Application.Run(new Signup());
    }
}

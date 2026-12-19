internal partial class Signup {
    static void SmokeTest(bool desktop=false) {
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".dat");
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        var test=new Signup(path) {Opacity=0,ShowInTaskbar=false};
        var ctx=new ApplicationContext();
        async Task Run() {
            try {
                test.birthday.Text="2000-02-29";
                if(!test.SaveDate() || ValidDate("2001-02-29") || ValidDate("9999-01-01"))throw new Exception("Date validation failed");
                using(var fresh=new Signup(path)){
                    fresh.LoadDate();
                    if(fresh.birthday.Text!="2000-02-29")throw new Exception("Date restore failed");
                }
                test.CreateControl();
                _=test.Handle;
                var web=test.web;
                if(web.Open || test.quantity.Value!=1 || !test.startButton.Enabled || test.stopButton.Enabled)throw new Exception("Idle state failed");
                if(desktop){
                    var original=Cursor.Position;
                    try {
                        using var launcher=new Form{Text="VXNQR · 로컬 입력 테스트",Width=320,Height=110,StartPosition=FormStartPosition.Manual,Location=new Point(650,180)};
                        launcher.Controls.Add(new Label{Text="로컬 테스트 창에서만 입력합니다.",Dock=DockStyle.Fill});
                        launcher.Show();
                        launcher.Activate();
                        await Task.Delay(500);
                        await web.Start(true,80,80,500,620,true);
                        await web.Fixture("<h2>Local input test</h2><select id='DayDropdown'><option disabled selected></option><option>01</option><option>02</option><option>03</option></select><br><input id='signup-username'><br><input type='password' id='signup-password'><br><button onclick='window.done=event.isTrusted'>Test</button>");
                        await web.ActivateFirst();
                        if(!await web.WaitForFocus())throw new Exception("Edge not foreground");
                        await Task.Delay(450);
                        await web.ExecuteScriptAsync("(()=>{window.__signupTarget=document.querySelector('select');window.__signupValue='03';return true})()");
                        await web.ChooseDate();
                        Console.WriteLine("PASS Windows date selection");
                        if(!await test.TypeField("signup-username","Test",test.page,test.typeScript) ||
                           !await test.TypeField("signup-password","A7!#",test.page,test.typeScript))
                            throw new Exception(test.typingError);
                        await web.ExecuteScriptAsync("!!(window.__signupTarget=document.querySelector('button'))");
                        await web.ClickTarget();
                        await Task.Delay(150);
                        if(await web.ExecuteScriptAsync("window.done && document.querySelector('input').value==='Test' && document.querySelector('input[type=password]').value==='A7!#'")!="true")
                            throw new Exception("Native input mismatch");
                        Console.WriteLine("PASS Windows cursor, click and keyboard on local form");
                        await web.FocusInput("signup-password");
                        await web.ExecuteScriptAsync("!!document.getElementById('signup-username').focus()");
                        if(await web.Key("signup-password","A7!#","X",true)!="changed" ||
                           await web.ExecuteScriptAsync("document.querySelector('input').value==='Test'")!="true")
                            throw new Exception("Input focus guard failed");
                        Console.WriteLine("PASS focus change guard");
                        return;
                    } finally {Cursor.Position=original;}
                }
                await web.Start(true);
                await web.OpenManualWindows(1,"about:blank");
                if(!await web.VerifyManualFixtures(1))throw new Exception("Single window failed");
                if(test.password.Text.Length!=20 || test.nameBox.Text.Length!=14)throw new Exception("Generation failed");
                await web.Fixture("<select id='YearDropdown'><option value=''></option><option>2000</option></select><select id='MonthDropdown'><option value=''></option><option>Feb</option></select><select id='DayDropdown'><option value=''></option><option>29</option></select><input id='signup-username'><input type='password' id='signup-password'><button disabled id='signup-button' onclick='window.count++'>Join</button>");
                if(!(await test.RunFill()).StartsWith("공식"))throw new Exception("Origin check failed");
                var js="""
                ((location)=>{
                  const fill=(FILL_JS);
                  window.times=[[],[]];window.dateTimes=[];
                  document.addEventListener("change",e=>{if(e.target.tagName==="SELECT")dateTimes.push(performance.now())});
                  document.addEventListener("input",e=>{
                    if(e.target.tagName!=="INPUT")return;
                    const field=e.target, i=field.id==="signup-password"?1:0;
                    times[i].push([performance.now(),field.value.length]);
                    if(i && field.value.length===6){
                      const replacement=field.cloneNode();
                      replacement.value=field.value;
                      field.replaceWith(replacement);
                    }
                  });
                  window.count=0;
                  return fill("Example","Dummy1234!","2000-03-29");
                })(new URL("https://www.roblox.com/ko/CreateAccount"))
                """.Replace("FILL_JS",test.script);
                if(!System.Text.Json.JsonSerializer.Deserialize<string>(await web.ExecuteScriptAsync(js)).Contains("선택할 수 없는"))
                    throw new Exception("Bad date accepted");
                var dateOp="(...args)=>((location)=>("+test.script+")(...args))(new URL('"+Url+"'))";
                if(await test.SetDate(dateOp,"2000-02-29",test.page)!="typing")throw new Exception("Date selection failed");
                var delays=await web.ExecuteScriptAsync("dateTimes.slice(1).map((t,i)=>Math.round(t-dateTimes[i]))");
                var ms=System.Text.Json.JsonSerializer.Deserialize<int[]>(delays);
                if(ms.Length!=2 || ms.Any(x=>x<850))throw new Exception("Date timing failed "+delays);
                Console.WriteLine("PASS date intervals ms "+delays);
                var op="(...args)=>((location)=>("+test.typeScript+")(...args))(new URL('"+Url+"'))";
                if(!await test.TypeField("signup-username","Example",test.page,op) ||
                   !await test.TypeField("signup-password","DemoPassword1234567!",test.page,op))throw new Exception(test.typingError);
                var rates=await web.ExecuteScriptAsync("times.map((v,i)=>v.length===[7,20][i] && v.every((p,j)=>p[1]===j+1)?Math.round(60000*(v.length-1)/(v.at(-1)[0]-v[0][0])):0)");
                if(System.Text.Json.JsonSerializer.Deserialize<int[]>(rates).Any(x=>x<250 || x>350))throw new Exception("Unexpected typing "+rates);
                Console.WriteLine("PASS replacement at 6, 20 characters. Measured chars/min "+rates);
                if(await test.TypeField("signup-password","Other",test.page,op))throw new Exception("Overwrite accepted");
                await web.ExecuteScriptAsync("document.getElementById('signup-password').value=''");
                var temporary="(...args)=>{const f=document.getElementById('signup-password');if(!window.testPause){window.testPause=2;f.disabled=true;}else if(--window.testPause===0)f.disabled=false;return ("+op+")(...args)}";
                if(!await test.TypeField("signup-password","Dummy1234!",test.page,temporary))throw new Exception(test.typingError);
                if(await web.ExecuteScriptAsync("document.getElementById('signup-password').value==='Dummy1234!'")!="true")throw new Exception("Recovery failed");
                Console.WriteLine("PASS temporary disable and conflict guard");
                var check="""
                ((location)=>{
                  const send=(SEND_JS),fill=(FILL_JS);
                  const button=document.getElementById('signup-button');
                  const disabled=send();button.disabled=false;
                  const field=document.getElementById('signup-username');
                  const guard=fill('Other','Ignored').startsWith("기존");
                  field.value='';const empty=send();field.value='Example';
                  return [guard,disabled,empty,send(),send(),window.count];
                })(new URL("https://www.roblox.com/ko/CreateAccount"))
                """.Replace("SEND_JS",test.submitScript).Replace("FILL_JS",test.script);
                if(await web.ExecuteScriptAsync("("+test.submitScript+")()")!="\"wrongPage\"" ||
                    await web.ExecuteScriptAsync(check)!="""[true,"disabled","incomplete","clicked","duplicate",1]""")
                    throw new Exception("Submit guard failed");
                var terms="""
                ((location)=>{
                  const send=(SEND_JS);
                  const root=document.createElement("div");
                  document.body.append(root);
                  root.innerHTML='<h2>동의 필요</h2>'+[
                    '필수 및 선택적 약관을 포함한 모든 약관에 동의합니다.',
                    '사용자 계약의 <a>이용 약관</a>을 검토했고 이에 동의하며 <a>개인정보 처리방침</a>을 인정합니다',
                    '개인정보의 제삼자 제공에 동의합니다',
                    '개인정보 국외 이전에 동의합니다',
                    '필수 개인정보의 수집 및 처리에 동의합니다',
                    '선택적 개인정보의 수집 및 처리에 동의합니다'
                  ].map(text=>'<label><input type=checkbox><span>'+text+'</span></label>').join('')+'<button>동의</button>';
                  const boxes=[...root.querySelectorAll("input")],button=root.querySelector("button");
                  let clicks=0,unwanted=0;
                  button.onclick=()=>clicks++;
                  boxes[0].onclick=boxes[5].onclick=()=>unwanted++;
                  const results=[];
                  boxes[5].checked=true;results.push(send(false));boxes[5].checked=false;
                  for(let i=0;i<4;i++)results.push(send(false));
                  button.disabled=true;results.push(send(false));button.disabled=false;
                  results.push(send(false),send(false),clicks,unwanted,boxes.map(b=>Number(b.checked)).join(''));
                  delete document.documentElement.dataset.vxnqrAgreed;
                  boxes[2].parentElement.querySelector("span").innerText="다른 약관";
                  results.push(send(false),clicks);
                  return results;
                })(new URL("https://www.roblox.com/ko/CreateAccount"))
                """.Replace("SEND_JS",test.submitScript);
                var actual=await web.ExecuteScriptAsync(terms);
                if(actual!="""["optional","required","required","required","required","waiting","agreed","agreed",1,0,"011110","review",1]""")
                    throw new Exception("Consent checks failed "+actual);
                Console.WriteLine("PASS required only, optional guard, disabled, single agreement, changed labels");
                Console.WriteLine("PASS date restore, validation, origin, overwrite, duplicate signup");
                await web.ExecuteScriptAsync("document.getElementById('signup-password').value=''");
                var typing=test.TypeField("signup-password","Test",test.page,op);
                test.StopAutomation();
                if(await typing || !test.stopped || await web.ExecuteScriptAsync("document.getElementById('signup-password').value.length")!="0")
                    throw new Exception("Stop failed");
                test.stopped=false;
                await web.Fixture("<input id='signup-username'><input id='signup-password' type='password'><button id='signup-button' onclick='window.done=event.isTrusted'>Join</button>");
                await web.ExecuteScriptAsync("document.body.onkeydown=()=>window.keys=(window.keys||0)+1");
                if(!await test.TypeField("signup-username","User123",test.page,test.typeScript) ||
                   !await test.TypeField("signup-password","Pass1!#x",test.page,test.typeScript))throw new Exception("Edge typing failed "+test.typingError);
                await web.ExecuteScriptAsync("!!(window.__signupTarget=document.getElementById('signup-button'))");
                await web.ClickTarget();
                if(await web.ExecuteScriptAsync("window.done && window.keys>5 && document.getElementById('signup-password').value==='Pass1!#x'")!="true")
                    throw new Exception("Edge click or keyboard failed");
                Console.WriteLine("PASS Edge mouse click and keyboard events in fixture");
                await web.Close();
                if(web.Open)throw new Exception("Close failed");
                await web.Start(true);
                if(!web.Open)throw new Exception("Reopen failed");
                await web.OpenManualWindows(3,"about:blank");
                await web.ActivateFirst();
                await web.Fixture("<input id='signup-username'>");
                await web.FocusInput("signup-username");
                if(await web.Key("signup-username","","A",true)!="ok" || !await web.VerifyManualFixtures(3))
                    throw new Exception("Manual window isolation failed");
                Console.WriteLine("PASS idle, 1 and 3 windows, first-only input");
                Console.WriteLine("PASS stop, Edge close and reopen");
                await web.Navigate(Url);
                for(int i=0;i<15;i++) {
                    await Task.Delay(1000);
                    var state=await web.ExecuteScriptAsync("JSON.stringify([location.pathname,document.querySelector('#signup-button')?.id,document.querySelectorAll('input[type=checkbox],[role=checkbox]').length])");
                    if(state.Contains("signup-button")){Console.WriteLine(state);break;}
                    if(i==14)throw new Exception("Live signup button not found");
                }
            } catch(Exception ex){ Console.WriteLine(ex.ToString()); Environment.ExitCode=1; }
            finally {await test.web.Close();File.Delete(path);test.Dispose();ctx.ExitThread();}
        }
        void Start(object sender,EventArgs e) { Application.Idle-=Start; _=Run(); }
        Application.Idle+=Start;
        Application.Run(ctx);
    }
}
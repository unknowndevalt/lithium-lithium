using System.Text.Json;

internal sealed partial class EdgeSession {
    public Func<bool> Cancelled=()=>false;
    async Task Guard() {
        if(Cancelled() || !Open || (Desktop && await ExecuteScriptAsync("document.hasFocus() && !document.hidden")!="true"))
            throw new OperationCanceledException();
        if(Desktop)CheckWindow();
    }
    async Task MoveTarget(bool click) {
        await Guard();
        if(await ExecuteScriptAsync("""
            (()=>{
                const t=window.__signupTarget;
                if(!t?.isConnected || t.disabled)return false;
                const el=t.getClientRects().length?t:t.labels?.[0];
                if(!el)return false;
                el.scrollIntoView({block:'center',inline:'nearest',behavior:'instant'});
                window.__signupVisible=el;
                return true;
            })()
            """)!="true")throw new OperationCanceledException();
        await Task.Delay(180);
        const string point="""
            (()=>{
                const el=window.__signupVisible;
                if(!el?.isConnected||!window.__signupTarget?.isConnected||window.__signupTarget.disabled)return null;
                const r=el.getBoundingClientRect();
                const x=Math.floor(el.tagName==='SELECT'?r.right-10:r.left+r.width/2),y=Math.floor(r.top+r.height/2);
                const hit=document.elementFromPoint(x,y);
                if(!hit|| !el.contains(hit)||hit.closest("a"))return null;
                const edge=(outerWidth-innerWidth)/2;
                return [x,y,Math.round((screenX+edge+x)*devicePixelRatio),
                  Math.round((screenY+outerHeight-innerHeight-edge+y)*devicePixelRatio)];
            })()
            """;
        var json=await ExecuteScriptAsync(point);
        var pos=JsonSerializer.Deserialize<int[]>(json);
        if(pos==null)throw new OperationCanceledException();
        if(Desktop){
            await ExecuteScriptAsync("""
                (()=>{
                    if(window.__trackPoint)removeEventListener('mousemove',window.__trackPoint,true);
                    window.__onTarget=false;
                    window.__trackPoint=e=>{if(e.isTrusted)window.__onTarget=window.__signupVisible.contains(e.target)&&!e.target.closest('a')};
                    addEventListener('mousemove',window.__trackPoint,true);
                    return true;
                })()
                """);
            var origin=Cursor.Position;
            if(origin==new Point(pos[2],pos[3]))origin.X+=8;
            for(int i=1;i<=10;i++){
                await Guard();
                Cursor.Position=new Point(origin.X+(pos[2]-origin.X)*i/10,origin.Y+(pos[3]-origin.Y)*i/10);
                await Task.Delay(20);
            }
        }
        if(!Desktop)await tab.Mouse.MoveAsync(pos[0],pos[1]);
        await Guard();
        if(await ExecuteScriptAsync(point)!=json || Cancelled())throw new OperationCanceledException();
        if(!click)return;
        if(!Desktop){await tab.Mouse.ClickAsync(pos[0],pos[1]);return;}
        await Task.Delay(100);
        if(await ExecuteScriptAsync("(removeEventListener('mousemove',window.__trackPoint,true),window.__onTarget)")!="true")throw new OperationCanceledException("Hover mismatch");
        NativeClick(new Point(pos[2],pos[3]));
    }
    public Task ClickTarget()=>MoveTarget(true);
    public async Task ChooseDate() {
        if(Desktop){
            try { await NativeDate(); return; }
            catch (OperationCanceledException) {
                await Task.Delay(200);
                boundWindow=0;
                try { await ExecuteScriptAsync("document.activeElement?.blur()"); } catch {}
                await Task.Delay(300);
            }
        }
        var target=JsonSerializer.Deserialize<string[]>(await ExecuteScriptAsync("[window.__signupTarget.id,window.__signupValue]"));
        if(target==null || target[0] is not ("YearDropdown" or "MonthDropdown" or "DayDropdown"))throw new OperationCanceledException();
        if(!Desktop) await MoveTarget(false);
        await tab.SelectAsync("#"+target[0],target[1]);
        await Task.Delay(150);
        await ExecuteScriptAsync("""
            (()=>{
                const el=document.getElementById(window.__signupTarget.id);
                if(el){el.dispatchEvent(new Event('input',{bubbles:true}));
                       el.dispatchEvent(new Event('change',{bubbles:true}));}
            })()
            """);
    }
    public async Task FocusInput(string id) {
        await Guard();
        await ExecuteScriptAsync("!!(window.__signupTarget=document.getElementById("+JsonSerializer.Serialize(id)+"))");
        await ClickTarget();
    }
    public async Task<string> Key(string id,string prefix,string ch,bool last) {
        await Guard();
        var args=JsonSerializer.Serialize(new[]{id,prefix,ch});
        var check="(([id,p,c])=>{const e=document.getElementById(id);if(!e || e.disabled || e.readOnly)return 'wait';"+
            "if(e.type!==(id==='signup-password'?'password':'text'))return 'changed';"+
            "if(e.value===p+c)return 'ok';if(e.value!==p)return 'changed';"+
            "if(e.maxLength>=0 && p.length+c.length>e.maxLength)return 'limit';"+
            "return document.activeElement===e && e.selectionStart===p.length && e.selectionEnd===p.length?'send':'focus';})("+args+")";
        async Task<string> State()=>JsonSerializer.Deserialize<string>(await ExecuteScriptAsync(check));
        var state=await State();
        if(state=="focus"){
            if(await ExecuteScriptAsync("document.activeElement===document.body")!="true")return "changed";
            await FocusInput(id);
            if(Desktop)Press(35);else await tab.Keyboard.PressAsync("End");
            state=await State();
        }
        if(state=="send"){
            await Guard();
            if(await State()!="send" || Cancelled())return "wait";
            if(Desktop){
                TextKey(ch);
                await Task.Delay(35);
            }else await tab.Keyboard.TypeAsync(ch);
            state=await State();
        }
        if(state=="ok" && last){
            if(Desktop){await Guard();Press(9);}else await tab.Keyboard.PressAsync("Tab");
        }
        return state=="send"?"wait":state;
    }
}
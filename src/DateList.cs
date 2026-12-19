using System.Windows.Automation;
using System.Text.Json;

internal sealed partial class EdgeSession {
    AutomationElement dateRoot;
    async Task PrepareList(){
        CheckWindow();
        var handle=GetForegroundWindow();
        dateRoot=await Task.Run(()=>AutomationElement.FromHandle(handle));
    }
    void CheckWindowRelaxed() {
        var handle=GetForegroundWindow();
        GetWindowThreadProcessId(handle,out var pid);
        if(!Open || Cancelled() || handle==0 || browser.Process?.Id!=pid ||
            new[]{1,2,16,17,18,27,91,92}.Any(k=>GetAsyncKeyState(k)<0))
            throw new OperationCanceledException("Foreground changed");
    }
    static AutomationElement[] Options(AutomationElement root) =>
        root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem))
        .Cast<AutomationElement>().ToArray();

    async Task SelectByMouse(string name) {
        await Task.Delay(500);
        for(int attempt=0;attempt<50;attempt++){
            CheckWindowRelaxed();
            var root=dateRoot;
            try {
                var fg=GetForegroundWindow();
                if(fg!=0 && fg!=boundWindow){
                    GetWindowThreadProcessId(fg,out var fgPid);
                    if(browser.Process?.Id==fgPid)
                        root=await Task.Run(()=>AutomationElement.FromHandle(fg));
                }
            } catch {}
            var rows=await Task.Run(()=>Options(root));
            var targets=rows.Where(x=>x.Current.Name.Trim()==name.Trim()).ToArray();
            if(targets.Length!=1){
                if(attempt<6){await Task.Delay(200);continue;}
                throw new OperationCanceledException("Ambiguous date item");
            }
            var target=targets[0];
            var visible=rows.Where(r=>!r.Current.IsOffscreen && !r.Current.BoundingRectangle.IsEmpty).ToArray();
            if(visible.Length==0){
                if(attempt<6){await Task.Delay(200);continue;}
                throw new OperationCanceledException("No visible items");
            }
            var scroll=target.Current.IsOffscreen;
            var row=scroll?visible[visible.Length/2]:target;
            var rect=row.Current.BoundingRectangle;
            var point=new Point((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2));
            var from=Cursor.Position;
            for(int i=1;i<=10;i++){
                CheckWindowRelaxed();
                Cursor.Position=new Point(from.X+(point.X-from.X)*i/10,from.Y+(point.Y-from.Y)*i/10);
                await Task.Delay(22);
            }
            var hit=await Task.Run(()=>AutomationElement.FromPoint(new System.Windows.Point(point.X,point.Y)));
            if(windowsTest)Console.WriteLine("Item hit "+hit.Current.ControlType.ProgrammaticName+" "+hit.Current.Name);
            if(Cursor.Position!=point || !(hit.Current.ControlType==ControlType.Document ||
                (hit.Current.ControlType==ControlType.ListItem && hit.Current.Name.Trim()==row.Current.Name.Trim())) ||
                row.Current.IsOffscreen || !row.Current.BoundingRectangle.Contains(point.X,point.Y))
                throw new OperationCanceledException("Date hit mismatch");
            GetWindowThreadProcessId(WindowFromPoint(point),out var pid);
            GetWindowThreadProcessId(boundWindow,out var expected);
            if(pid!=expected)throw new OperationCanceledException("Popup process changed");
            if(!scroll){
                Dispatch(new Input{mouseFlags=2},new Input{mouseFlags=4});
                return;
            }
            Dispatch(new Input{mouseFlags=2048,mouseData=Array.IndexOf(rows,target)>Array.IndexOf(rows,row)?-120:120});
            await Task.Delay(180);
        }
        throw new OperationCanceledException("Date item not found");
    }
}
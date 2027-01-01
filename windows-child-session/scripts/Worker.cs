// Copyright (C) 2027 xrl2004
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Security.Principal;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Automation;
using System.Web.Script.Serialization;

public class Request {
 public string action,target,app,name,automationId,value,expires,binding;
 public int x,y,toX,toY,width,height,steps,state;
 public bool screen;
}

class ChildWorker {
    [DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int sid,int info,out IntPtr data,out int len);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EnumProc callback,IntPtr data);
    delegate bool EnumProc(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder b,int n);

    static int State(){
        IntPtr p; int n;
        if(!WTSQuerySessionInformationW(IntPtr.Zero,here,8,out p,out n))return -1;
        try{return n==4?Marshal.ReadInt32(p):-1;}finally{WTSFreeMemory(p);}
    }
        static string Class(IntPtr h){
        var b=new System.Text.StringBuilder(256);
        GetClassName(h,b,b.Capacity);return b.ToString();
    }
    static int Owner(IntPtr h){
        int pid; GetWindowThreadProcessId(h,out pid);
        if(pid<=0)return -1;
        try{var p=Process.GetProcessById(pid);return p.SessionId==here ? pid:-1;}
        catch(ArgumentException){return -1;}
    }
    [StructLayout(LayoutKind.Sequential)] struct Box {public int left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Mouse {public int x,y,data,flags,time;public IntPtr extra;}
    [StructLayout(LayoutKind.Sequential)] struct Key {public ushort vk,scan;public int flags,time;public IntPtr extra;}
    [StructLayout(LayoutKind.Explicit)] struct Data {
        [FieldOffset(0)] public Mouse mouse;
        [FieldOffset(0)] public Key key;
    }
    [StructLayout(LayoutKind.Sequential)] struct Input {public int kind;public Data data;}
    [StructLayout(LayoutKind.Sequential)] struct Gui {public int size,flags;public IntPtr active,focus,capture,menu,move,caret;public Box rect;}
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint t,ref Gui g);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box b);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int n);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] input,int size);
    static Input M(int flags,int x=0,int y=0){
        Input i=new Input();i.data.mouse.flags=flags;i.data.mouse.x=x;i.data.mouse.y=y;return i;
    }

 static Request q;
 static string dir,basePath;
 static int here=Process.GetCurrentProcess().SessionId,main,expected;
 static IntPtr top;
 static JavaScriptSerializer json=new JavaScriptSerializer();
 static void Check(bool cond,string msg){if(!cond)throw new InvalidOperationException(msg);}
 static bool Isolated(int session,int wanted,int console,int parent){
    return session>0 && session==wanted && parent>0 && parent==console && session!=parent;
 }
 static bool Bound(){
    if(String.IsNullOrEmpty(q.binding) || File.Exists(Path.Combine(basePath,"disconnect")))return false;
    if(File.ReadAllText(Path.Combine(basePath,"online"))!=q.binding)return false;
    int pid;
    if(!int.TryParse(q.binding.Split('-')[0],out pid))return false;
    using(var p=Process.GetProcessById(pid)){
       return p.SessionId==main && p.ProcessName=="ChildConnect" &&
          q.binding==pid+"-"+p.StartTime.ToUniversalTime().Ticks+"-"+here && !p.HasExited;
    }
 }
 static void Guard(){
    Check(Isolated(here,expected,(int)WTSGetActiveConsoleSessionId(),main),"session blocked");
    Check(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator),"elevated");
    Check(q!=null && DateTime.UtcNow.Ticks<long.Parse(q.expires) && !File.Exists(Path.Combine(basePath,"STOP")),"expired or stopped");
    int s=State();
    Check(q.state==s && s==0 && Bound(),"client changed or child inactive");
    if(top!=IntPtr.Zero)Check(Token(top)==q.target && IsWindowVisible(top),"stale target");
 }
 static string Token(IntPtr h){
    int pid=Owner(h);if(pid<=0)return "";
    try{return h.ToInt64()+"-"+pid+"-"+Process.GetProcessById(pid).StartTime.ToUniversalTime().Ticks;}
    catch(Exception){return "";}
 }
 static string Proc(IntPtr h){return Process.GetProcessById(Owner(h)).ProcessName;}
 static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static string Short(string s){return s==null?"":s.Substring(0,Math.Min(80,s.Length));}
 static object ListWindows(){
    Check(q.app.Length>0,"process name required");
    var list=new List<object>();
    EnumWindows(delegate(IntPtr h,IntPtr unused){
       try{
          if(IsWindowVisible(h) && Owner(h)>0 && Same(Proc(h),q.app)){
             string token=Token(h); Box b;
             if(token!="" && GetWindowRect(h,out b))list.Add(new{target=token,kind=Class(h),width=b.right-b.left,height=b.bottom-b.top});
          }
       }catch(Exception){}
       return list.Count<20;
    },IntPtr.Zero);return list;
 }
 static object Launch(){
    string app=q.app.ToLowerInvariant(),proc,exe;
    switch(app){
      case "notepad": proc="Notepad";exe=Path.Combine(Environment.SystemDirectory,"notepad.exe");break;
      case "paint":proc="mspaint";exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\mspaint.exe");break;
      case "calc":proc="CalculatorApp";exe=Path.Combine(Environment.SystemDirectory,"calc.exe");break;
      default:throw new InvalidOperationException("unsupported launcher");
    }
    foreach(var p in Process.GetProcessesByName(proc))Check(p.SessionId==here,"app also running outside child");
    Guard();Process.Start(new ProcessStartInfo(exe){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory});
    return new{requested=proc,verify="windows"};
 }
 static object Controls(){
    var matches=new List<AutomationElement>();
    var rows=new List<object>();
    var roots=new List<IntPtr>();
    EnumChildWindows(top,delegate(IntPtr h,IntPtr ignored){
       if(Owner(h)>0 && IsWindowVisible(h) && Class(h)=="Microsoft.UI.Content.DesktopChildSiteBridge")roots.Add(h);
       return true;
    },IntPtr.Zero);
    if(roots.Count!=1){roots.Clear();roots.Add(top);}
    var cond=new List<Condition>();
    if(q.automationId.Length>0)cond.Add(new PropertyCondition(AutomationElement.AutomationIdProperty,q.automationId));
    if(q.name.Length>0)cond.Add(new PropertyCondition(AutomationElement.NameProperty,q.name));
    if(q.action=="invoke")Check(cond.Count>0,"require exact id or name");
    Condition filter=cond.Count==0?Condition.TrueCondition:cond.Count==1?cond[0]:new AndCondition(cond.ToArray());
    var root=AutomationElement.FromHandle(roots[0]);
    var cache=new CacheRequest();
    foreach(var a in new[]{AutomationElement.NameProperty,AutomationElement.AutomationIdProperty,AutomationElement.ControlTypeProperty,AutomationElement.IsEnabledProperty,AutomationElement.IsPasswordProperty,AutomationElement.ProcessIdProperty})cache.Add(a);
    int count;
    using(cache.Activate()){
       var items=root.FindAll(TreeScope.Descendants,filter);
       count=items.Count;
       foreach(AutomationElement el in items){
          var c=el.Cached;
          if(c.IsPassword || c.ProcessId<=0 || Process.GetProcessById(c.ProcessId).SessionId!=here)continue;
          matches.Add(el);
          if(rows.Count<25){
             object range=null;
             if(c.ControlType==ControlType.Slider && cond.Count>0 && el.TryGetCurrentPattern(RangeValuePattern.Pattern,out range))
                range=((RangeValuePattern)range).Current.Value;
             rows.Add(new{id=Short(c.AutomationId),label=Short(c.Name),type=c.ControlType.ProgrammaticName,enabled=c.IsEnabled,range});
          }
       }
    }
    if(q.action=="inspect")return new{total=count,controls=rows};
    Check(count==1 && matches.Count==1 && matches[0].Cached.IsEnabled,"ambiguous, protected or disabled");
    var invoke=(InvokePattern)matches[0].GetCurrentPattern(InvokePattern.Pattern);
    Guard();invoke.Invoke();return new{invoked=rows[0]};
 }
 static Box Bounds(){
    Box b;Check(GetWindowRect(top,out b)&&b.right>b.left&&b.bottom>b.top,"window size");return b;
 }
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint code);
 static bool Hit(Point point){return GetAncestor(WindowFromPoint(point),2)==top;}
 static Point At(int x,int y){
    var b=Bounds();var pt=new Point(b.left+x,b.top+y);
    Check(x>=0&&y>=0&&x<b.right-b.left&&y<b.bottom-b.top&&pt.X>=0&&pt.Y>=0&&pt.X<GetSystemMetrics(0)&&pt.Y<GetSystemMetrics(1)&&Hit(pt),"outside or covered");
    return pt;
 }
 static object Capture(){
    var b=Bounds();int x=Math.Max(0,q.x),y=Math.Max(0,q.y);
    int w=q.width==0?b.right-b.left-x:q.width,h=q.height==0?b.bottom-b.top-y:q.height;
    Check(w>0&&h>0&&x<=b.right-b.left-w&&y<=b.bottom-b.top-h&&(long)w*h<=12000000,"bad crop");
    var path=Path.Combine(dir,"capture.png");
    Guard();
    using(var bitmap=new Bitmap(w,h,PixelFormat.Format24bppRgb)){
       using(var g=Graphics.FromImage(bitmap)){
          if(q.screen){
             Focus(false);
             At(x,y);At(x+w-1,y+h-1);
             g.CopyFromScreen(b.left+x,b.top+y,0,0,bitmap.Size);
          }else{
             Check((long)(b.right-b.left)*(b.bottom-b.top)<=20000000,"oversized window");
             using(var full=new Bitmap(b.right-b.left,b.bottom-b.top,PixelFormat.Format24bppRgb)){
                using(var fg=Graphics.FromImage(full)){
                    IntPtr dc=fg.GetHdc();
                    try{Check(PrintWindow(top,dc,2),"window capture failed");}
                    finally{fg.ReleaseHdc(dc);}
                }
                g.DrawImageUnscaled(full,-x,-y);
             }
          }
       }
       Guard();bitmap.Save(path,ImageFormat.Png);
    }
    return new{path,width=w,height=h,x,y};
 }

 static void Focus(bool keyboard){
    Guard();
    Check(GetForegroundWindow()==top,"need explicit child focus");
    Gui g=new Gui();g.size=Marshal.SizeOf(g);
    Check(GetGUIThreadInfo(0,ref g)&&g.active==top&&g.menu==IntPtr.Zero,"foreground changed");
    if(keyboard){
       Check(g.focus!=IntPtr.Zero&&Owner(g.focus)>0&&GetAncestor(g.focus,2)==top,"keyboard target changed");
       var field=AutomationElement.FocusedElement;
       Check(field!=null&&!field.Current.IsPassword&&Process.GetProcessById(field.Current.ProcessId).SessionId==here,"cannot verify non-password field");
    }
    foreach(int k in new[]{16,17,18,27,91,92})Check(GetAsyncKeyState(k)>=0,"modifier or Esc held");
 }
 static void Send(params Input[] events){
    Focus(events[0].kind==1);
    Guard(); Check(GetForegroundWindow()==top,"foreground lost");
    Check(SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(Input)))==events.Length,"partial input, inspect before continuing");
 }
 static void Move(Point pt){
    int w=GetSystemMetrics(0),h=GetSystemMetrics(1);
    Check(Hit(pt),"point covered");
    Send(M(0x8001,(int)((pt.X+.5)*65536/w),(int)((pt.Y+.5)*65536/h)));
    Thread.Sleep(45);Point now;
    Check(GetCursorPos(out now)&&now==pt&&Hit(pt),"pointer moved or covered");
 }
 static Input Keyboard(int vk,int scan,int flags){
    Input i=new Input();i.kind=1;i.data.key.vk=(ushort)vk;i.data.key.scan=(ushort)scan;i.data.key.flags=flags;return i;
 }
 static Input[] Keys(string chord){
    var parts=chord.ToUpperInvariant().Split('+');
    Check(parts.Length<=3,"unsupported chord");
    var keys=new List<int>();
    for(int j=0;j<parts.Length-1;j++){
       int k=parts[j]=="CTRL"?17:parts[j]=="SHIFT"?16:0;
       Check(k!=0&&!keys.Contains(k),"only Ctrl and Shift");keys.Add(k);
    }
    string last=parts[parts.Length-1];
    var names=new Dictionary<string,int>{{"TAB",9},{"ENTER",13},{"SPACE",32},{"BACKSPACE",8},{"DELETE",46},{"LEFT",37},{"RIGHT",39},{"UP",38},{"DOWN",40},{"HOME",36},{"END",35},{"PGUP",33},{"PGDN",34}};
    int vk;
    if(!names.TryGetValue(last,out vk)){
       Check(last.Length==1&&"ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".Contains(last),"unsupported key");vk=last[0];
    }
    Check(!(keys.Contains(17)&&"CVX".IndexOf((char)vk)>=0)&&!(keys.Contains(17)&&vk==45)&&!(keys.Contains(16)&&vk==46),"clipboard combination blocked");
    keys.Add(vk);var batch=new List<Input>();
    foreach(int k in keys)batch.Add(Keyboard(k,0,k>=33&&k<=46?1:0));
    keys.Reverse();foreach(int k in keys)batch.Add(Keyboard(k,0,k>=33&&k<=46?3:2));
    return batch.ToArray();
 }
 static object Physical(){
    if(q.action=="focus"){
       Guard();Check(SetForegroundWindow(top)||GetForegroundWindow()==top,"focus refused");
       Thread.Sleep(220);Focus(false);return "child foreground verified";
    }
    if(q.action=="text"){
       Check(q.value.Length>0&&q.value.Length<=256,"text length 1..256");
       foreach(char c in q.value)Check(!char.IsControl(c),"use separate key");
       // Let the foreground editor process each VK_PACKET before queuing another one.
       foreach(char c in q.value){
          Send(Keyboard(0,c,4),Keyboard(0,c,6));
          Thread.Sleep(35);
       }
       return new{sentChars=q.value.Length};
    }
    if(q.action=="key"){Send(Keys(q.value));return "key sent";}
    Check(q.action=="move"||q.action=="click"||q.action=="drag"||q.action=="scroll","unknown action");
    Focus(false);Check(GetAsyncKeyState(1)>=0&&GetAsyncKeyState(2)>=0,"mouse held");
    var a=At(q.x,q.y);Move(a);
    if(q.action=="click"){Check(At(q.x,q.y)==a,"window moved");Send(M(2),M(4));}
    if(q.action=="scroll"){
       Check(q.steps!=0&&q.steps>=-10&&q.steps<=10,"wheel range");
       Input wheel=M(0x800);wheel.data.mouse.data=120*q.steps;Send(wheel);
    }
    if(q.action=="drag"){
       var b=At(q.toX,q.toY);
       var path=new List<Point>();
       for(int i=1;i<=16;i++)path.Add(At(q.x+(q.toX-q.x)*i/16,q.y+(q.toY-q.y)*i/16));
       Check(At(q.x,q.y)==a&&path[15]==b,"window moved");
       Send(M(2));
       try{foreach(var pt in path)Move(pt);}
       finally{
          // Release only this worker's button, including cancellation paths.
          Check(SendInput(1,new[]{M(4)},Marshal.SizeOf(typeof(Input)))==1,"button release failed");
       }
    }
    return q.action+" sent";
 }
 static object Execute(){
    Guard();SetProcessDPIAware();
    if(q.action=="windows")return ListWindows();
    if(q.action=="launch")return Launch();
    top=new IntPtr(long.Parse(q.target.Split('-')[0]));
    Check(top!=IntPtr.Zero&&IsWindowVisible(top)&&GetAncestor(top,2)==top&&Owner(top)>0,"invalid target");
    Guard();
    if(q.action=="inspect"||q.action=="invoke")return Controls();
    if(q.action=="shot")return Capture();
    return Physical();
 }
 static bool Reject(string chord){try{Keys(chord);return false;}catch(InvalidOperationException){return true;}}
 static int Main(string[] args){
    if(args.Length==1&&args[0]=="test"){
       Check(Isolated(2,2,1,1)&&!Isolated(1,1,1,1)&&!Isolated(2,3,1,1)&&!Isolated(2,2,3,1)&&!Isolated(0,0,1,1),"isolation");
       q=new Request();Check(!Bound(),"missing binding");
       Check(Reject("Ctrl+V")&&Reject("Win+R")&&Reject("Alt+Tab")&&Reject("Ctrl+X")&&Keys("Ctrl+Shift+Z").Length==6,"keys");
       Check(M(0x8001,123,456).data.mouse.y==456 && Keyboard(0,0x4e2d,4).data.key.scan==0x4e2d,"input encoding");
       Check(Marshal.SizeOf(typeof(Input))==(IntPtr.Size==8?40:28),"INPUT layout");return 0;
    }
    Guid id;
    if(args.Length!=3||!int.TryParse(args[0],out expected)||!int.TryParse(args[1],out main)||!Guid.TryParseExact(args[2],"N",out id))return 2;
    basePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexChildSessionShare");
    dir=Path.Combine(basePath,id.ToString("N"));
    if(!Directory.Exists(dir))return 3;
    object result;var sw=Stopwatch.StartNew();
    try{
       q=json.Deserialize<Request>(File.ReadAllText(Path.Combine(dir,"request.json")));
       var data=Execute();result=new{ok=true,session=here,state=q.state,ms=sw.ElapsedMilliseconds,data};
    }catch(Exception e){
       result=new{ok=false,session=here,error=e is InvalidOperationException?e.Message:e.GetType().Name,hr=e.HResult};
    }
    File.WriteAllText(Path.Combine(dir,"result.json"),json.Serialize(result));
    File.WriteAllText(Path.Combine(dir,"done"),"");
    return 0;
 }
}

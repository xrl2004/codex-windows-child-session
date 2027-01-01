// Copyright (C) 2027 xrl2004
// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;
[ComImport,Guid("302D8188-0052-4807-806A-362B628F9AC5"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Ext {
 void Set([MarshalAs(UnmanagedType.BStr)] string key,[MarshalAs(UnmanagedType.Struct)] ref object val);
 [return:MarshalAs(UnmanagedType.Struct)] object Get([MarshalAs(UnmanagedType.BStr)]string key);
}
class Host:AxHost{
 public Host():base("A0C63C30-F08D-4AB4-907C-34905D770C7D"){}
 public dynamic Rdp(){return GetOcx();}
}
class Probe:Form{
 protected override bool ShowWithoutActivation {get{return true;}}
 [DllImport("wtsapi32.dll")] static extern bool WTSGetChildSessionId(out uint id);
 static void Log(object o){File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexChildSessionShare","client.log"),DateTime.Now.ToString("T")+" "+o+"\r\n");}
 [DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
 [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int id,int info,out IntPtr p,out int n);
 [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
 [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetTokenInformation(IntPtr token,int type,IntPtr buffer,int size,out int used);
 static string LoginId(){
    using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent()){
      IntPtr buffer=Marshal.AllocHGlobal(128);
      try{
        int n;
        if(!GetTokenInformation(identity.Token,10,buffer,128,out n)||n<16)throw new InvalidOperationException();
        return Marshal.ReadInt64(buffer,8).ToString("X16");
      }finally{Marshal.FreeHGlobal(buffer);}
    }
 }
 static bool Active(int id){
    IntPtr ptr;int size;
    if(id<=0 || !WTSQuerySessionInformationW(IntPtr.Zero,id,8,out ptr,out size))return false;
    try{return size==4 && Marshal.ReadInt32(ptr)==0;}finally{WTSFreeMemory(ptr);}
 }
 [DllImport("wtsapi32.dll")] static extern bool WTSIsChildSessionsEnabled(out bool enabled);
 static bool ConsoleOnly(int here,uint active){return here>0 && here==(int)active;}
 [STAThread]static int Main(string[] args){
   try{
    if(args.Length!=1)return 2;
    int here=Process.GetCurrentProcess().SessionId;
    if(args[0]=="selftest")return ConsoleOnly(1,1)&&!ConsoleOnly(2,1)&&!ConsoleOnly(0,0)&&!ConsoleOnly(1,uint.MaxValue)&&LoginId().Length==16?0:1;
    if(!ConsoleOnly(here,WTSGetActiveConsoleSessionId())||!Active(here))return 3;
    bool enabled;if(!WTSIsChildSessionsEnabled(out enabled)||!enabled)return 8;
    bool startup=args[0]=="resident-logon";
    if(!startup && args[0]!="manual-approved")return 2;
    string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexChildSessionShare");
    Directory.CreateDirectory(root);Directory.SetCurrentDirectory(root);
    if(File.Exists("STOP")||(startup&&!File.Exists("resident.enabled")))return 4;
    bool first;
    using(var mutex=new System.Threading.Mutex(true,@"Local\Codex.ChildSession.ResidentV1",out first)){
       if(!first)return 5;
       uint child;
       if(WTSGetChildSessionId(out child)&&Active((int)child))return 6;
       if(startup){
         string stamp=LoginId()+"-"+here;
         using(var marker=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\CodexChildSessionShareLogin",Microsoft.Win32.RegistryKeyPermissionCheck.ReadWriteSubTree,Microsoft.Win32.RegistryOptions.Volatile)){if((string)marker.GetValue("LastAttempt")==stamp)return 7;
         marker.SetValue("LastAttempt",stamp);}
       }
       if(File.Exists("disconnect"))File.Delete("disconnect");
       if(File.Exists("STOP")||!ConsoleOnly(here,WTSGetActiveConsoleSessionId())||!Active(here))return 4;
       Log(startup?"resident-logon":"manual");
       try{RunClient();}finally{if(File.Exists("online"))File.Delete("online");}
       return 0;
    }
   } catch(Exception e){try{Log(e.GetType().Name+" hr="+e.HResult);}catch{}return 9;}
 }
 static void RunClient(){

 try{
 var f=new Probe(); f.ShowInTaskbar=true;f.Text="localhost - Windows child session";f.StartPosition=FormStartPosition.Manual;f.Location=new System.Drawing.Point(40,40);f.ClientSize=new System.Drawing.Size(1280,800);
 var host=new Host();host.Dock=DockStyle.Fill;f.Controls.Add(host);f.Show();Application.DoEvents();
 dynamic r=host.Rdp();Ext x=(Ext)(object)r;object yes=true;
 r.Server="localhost"; r.DesktopWidth=1280;r.DesktopHeight=800;
 r.AdvancedSettings7.RedirectClipboard=false;
 r.AdvancedSettings7.RedirectDrives=false;
 r.AdvancedSettings7.RedirectPrinters=false;
 r.AdvancedSettings7.EnableCredSspSupport=true;
 r.AdvancedSettings7.EnableAutoReconnect=false;
 x.Set("ConnectToChildSession",ref yes);Log("child flag "+x.Get("ConnectToChildSession"));
 if(!Convert.ToBoolean(x.Get("ConnectToChildSession")))return;
 r.Connect(); var sw=Stopwatch.StartNew();int last=-1;uint old=0;
 while(!File.Exists("disconnect") && !File.Exists("STOP")){
 Application.DoEvents();if(f.IsDisposed)return;int state=(int)r.Connected;uint id; if(state==1 && f.Left>=0){f.Opacity=0;f.ShowInTaskbar=false;f.Location=new System.Drawing.Point(-12000,-12000);}
 if(state!=last){Log("state "+state+" reason "+r.ExtendedDisconnectReason);last=state;}
 if(state==1 && WTSGetChildSessionId(out id)&&id!=old && id>0 && id<uint.MaxValue){
    using(var proc=Process.GetCurrentProcess()){
       File.WriteAllText("online",proc.Id+"-"+proc.StartTime.ToUniversalTime().Ticks+"-"+id);
    }
    Log("child id "+id);old=id;
 }
 if(state==0 && (old!=0 || sw.Elapsed.TotalSeconds>3))break;
 if(old==0 && sw.Elapsed.TotalSeconds>180)break;
 System.Threading.Thread.Sleep(old==0?80:220);}
 if(!f.IsDisposed && (int)r.Connected!=0)r.Disconnect();
 f.Dispose();Log("finished");
 }catch(Exception e){Log(e.GetType().Name+" hr="+e.HResult);}
 }
}

param([string]$Out, [switch]$WaitEnter)
# Captures only the game window. With -WaitEnter: first wait until the server logs the next world entry.
Add-Type -ReferencedAssemblies System.Drawing @'
using System;using System.Drawing;using System.Runtime.InteropServices;
public class Win{[DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);[DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();
public struct R{public int L,T,Rr,B;}
public static string Shot(IntPtr h,string f){SetProcessDPIAware();R r;GetWindowRect(h,out r);int w=r.Rr-r.L,q=r.B-r.T;if(w<200||q<200)return "Fenster minimiert";using(var b=new Bitmap(w,q)){using(var g=Graphics.FromImage(b)){var d=g.GetHdc();PrintWindow(h,d,2);g.ReleaseHdc(d);}using(var s=new Bitmap(b,new Size(w>1400?1400:w,w>1400?q*1400/w:q)))s.Save(f);}return w+"x"+q;}}
'@
$log=(Join-Path $PSScriptRoot '..\..\data\server.log')
if($WaitEnter){
  $n=@(Select-String -Path $log -Pattern 'betritt die Welt' -Encoding utf8).Count
  $seen=$false
  while($true){
    if(@(Select-String -Path $log -Pattern 'betritt die Welt' -Encoding utf8).Count -gt $n){ 'eingetreten'; Start-Sleep 9; break }
    $p=Get-Process gujianol -ErrorAction SilentlyContinue
    if($p){$seen=$true} elseif($seen){ 'Client beendet'; exit }
    Start-Sleep 2
  }
}
$p=Get-Process gujianol -ErrorAction SilentlyContinue | Select-Object -First 1
if($p){ [Win]::Shot($p.MainWindowHandle,$Out); Get-Date -Format HH:mm:ss } else { 'kein Client' }

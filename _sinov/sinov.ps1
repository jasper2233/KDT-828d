param([string]$bosqich)
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class M { [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint f,uint x,uint y,uint d,IntPtr e);
[DllImport("user32.dll")] public static extern void keybd_event(byte v,byte s,uint f,IntPtr e);
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
public static void Bos(int x,int y){ SetCursorPos(x,y); System.Threading.Thread.Sleep(150); mouse_event(2,0,0,0,IntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(4,0,0,0,IntPtr.Zero); System.Threading.Thread.Sleep(700);} }
"@
$p = Get-Process OzPanel -ErrorAction Stop
foreach ($q in $bosqich.Split(';')) {
  [M]::keybd_event(0x12,0,0,[IntPtr]::Zero); [M]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; [M]::keybd_event(0x12,0,2,[IntPtr]::Zero); Start-Sleep -Milliseconds 300
  $pid2 = 0; [M]::GetWindowThreadProcessId([M]::GetForegroundWindow(), [ref]$pid2) | Out-Null
  if ($pid2 -ne $p.Id) { Write-Output "TO'XTADI: oldinda panel emas (pid $pid2)"; exit 1 }
  $k = $q.Split(','); [M]::Bos([int]$k[0], [int]$k[1]); Write-Output "bosildi $q"
}

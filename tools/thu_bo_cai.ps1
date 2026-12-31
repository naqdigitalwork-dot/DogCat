
# Thu bo cai: powershell -File tools\thu_bo_cai.ps1 -Setup PhatHanh\MousePals-Setup.exe -Dir <thu muc thu> -Out <thu muc anh> [-MoApp]
# -MoApp: thu ca nut Mo MousePals, ban MousePals dang chay se bi dong.
param([Parameter(Mandatory)][string]$Setup,[Parameter(Mandatory)][string]$Dir,[Parameter(Mandatory)][string]$Out,[switch]$MoApp)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Cam { [StructLayout(LayoutKind.Sequential)] struct R { public int L,T,Rr,B; } [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr d, uint f); [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 public static void Shot(IntPtr h, string f) { SetProcessDPIAware(); R r; GetWindowRect(h, out r); using (Bitmap b = new Bitmap(r.Rr-r.L, r.B-r.T)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr d = g.GetHdc(); PrintWindow(h, d, 2); g.ReleaseHdc(d); } b.Save(f); } } }
"@
$run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $app='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MousePals'
$menu=Join-Path ([Environment]::GetFolderPath('Programs')) 'MousePals.lnk'; $desk=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'MousePals.lnk'
$script:bad=0; $ver=((Get-Item $Setup).VersionInfo.FileVersion -split '\.')[0..2] -join '.'
function Check($ok,$what){ if($ok){"  dat   $what"}else{"  HONG  $what";$script:bad++} }
function Win($procId){ $c=New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty,$procId); for($i=0;$i -lt 60;$i++){ $w=[Windows.Automation.AutomationElement]::RootElement.FindFirst('Children',$c); if($w){return $w}; Start-Sleep -Milliseconds 150 }; throw 'khong thay cua so' }
function El($w,$id){ $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::AutomationIdProperty,$id))) }
function Press($w,$id){ (El $w $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Until($w,$text){ for($i=0;$i -lt 80;$i++){ if((El $w 'Head').Current.Name -like $text){return $true}; Start-Sleep -Milliseconds 150 }; return $false }
function Snap($w,$n){ Start-Sleep -Milliseconds 500; [Cam]::Shot([IntPtr]$w.Current.NativeWindowHandle,(Join-Path $Out $n)) }
function Quiet($exe,$a){ $p=Start-Process $exe -ArgumentList $a -PassThru -Wait -WindowStyle Hidden; $p.ExitCode }
if((Test-Path $app) -or (Test-Path $menu) -or (Test-Path $desk)){ throw 'may da cai MousePals, khong thu de' }
$keep=(Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue).MousePals
try {
 'cai bang cua so'
 $p=Start-Process $Setup -ArgumentList ('"--thu-muc='+$Dir+'"') -PassThru; $w=Win $p.Id; $null=Until $w '*MousePals*'; Snap $w '1.png'
 Press $w 'Main'; Check (Until $w 'Xong*') 'bam Cai dat thi bao Xong'; Snap $w '2.png'; Press $w 'Other'; Check ($p.WaitForExit(5000)) 'bam Dong thi thoat'
 Check ((Get-ChildItem $Dir -Recurse -File).Count -eq 7) 'du 7 file'; Check (-not (Get-ChildItem $Dir -Recurse -Filter *.moi)) 'khong sot file tam'
 $sa=New-Object -ComObject Shell.Application; function Goal($l){ $sa.Namespace((Split-Path $l)).ParseName((Split-Path $l -Leaf)).GetLink.Path }; Check ((Goal $menu) -eq "$Dir\MousePals.exe") "bieu tuong menu Start tro dung: $(Goal $menu)"; Check ((Goal $desk) -eq "$Dir\MousePals.exe") 'bieu tuong ngoai man hinh tro dung'
 $k=Get-ItemProperty $app; Check ($k.DisplayVersion -eq $ver -and $k.InstallLocation -eq $Dir -and $k.UninstallString -eq ('"'+$Dir+'\GoBo.exe" --go')) "co trong danh sach app cua Windows ($($k.DisplayName) $($k.DisplayVersion), $($k.EstimatedSize) KB)"
 'app chay tu cho da cai'
 $q=Start-Process "$Dir\MousePals.exe" -ArgumentList ('"--chup='+$Out+'\app"') -PassThru; Check ($q.WaitForExit(35000)) 'chay va tu thoat'; Check ((Get-ChildItem "$Out\app" -Filter *.png).Count -eq 20) 'chup du 20 trang'
 'cap nhat'
 New-Item "$Dir\DuLieu" -ItemType Directory -Force | Out-Null; Set-Content "$Dir\DuLieu\caidat.json" '{"Pet": 3}'; Set-Content "$Dir\cua_toi.txt" 'giu lai'; Set-ItemProperty $app DisplayVersion '1.0.0'; Set-Content "$Dir\HUONG_DAN.md" 'cu'
 $p=Start-Process $Setup -PassThru -ArgumentList ('"--thu-muc='+$Dir+'"'); $w=Win $p.Id; Check (Until $w 'C*MousePals') 'nhan ra ban cu'; Snap $w '3.png'; Press $w 'Other'; $null=$p.WaitForExit(5000)
 $r0=(Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue).MousePals
 Check ((Quiet $Setup ('--im-lang "--thu-muc='+$Dir+'"')) -eq 0) 'cap nhat im lang'; Check ((Get-Content "$Dir\DuLieu\caidat.json") -eq '{"Pet": 3}') 'giu cai dat cu'; Check ((Get-Item "$Dir\HUONG_DAN.md").Length -gt 1000 -and (Get-ItemProperty $app).DisplayVersion -eq $ver) 'file va so phien ban da moi'
 Check ((Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue).MousePals -eq $r0) 'im lang thi khong dung toi muc tu chay'
 'file bi khoa giua chung'
 Copy-Item "$Dir\MousePalsCanh.exe" "$Out\canh.exe"; Set-Content "$Dir\MousePalsCanh.exe" 'ban cu'
 $lock=[IO.File]::Open("$Dir\MousePals.exe.config",'Open','Read','Read'); $h=(Get-FileHash "$Dir\MousePals.exe").Hash; $code=Quiet $Setup ('--im-lang "--thu-muc='+$Dir+'"'); $lock.Close()
 Check ($code -eq 1) 'bao loi'; Check (-not (Get-ChildItem $Dir -Recurse -Filter *.moi)) 'don file tam'; Check ((Get-Content "$Dir\MousePalsCanh.exe") -eq 'ban cu' -and (Test-Path "$Dir\MousePals.exe.config") -and (Get-FileHash "$Dir\MousePals.exe").Hash -eq $h -and -not (Get-ChildItem $Dir -Recurse -Filter *.cu)) 'tra lai du file cua ban cu'; Copy-Item "$Out\canh.exe" "$Dir\MousePalsCanh.exe" -Force
 'go bang cua so'
 Start-Process "$Dir\GoBo.exe" -ArgumentList '--go'; for($i=0;$i -lt 40;$i++){ $g=Get-Process MousePals-GoBo -ErrorAction SilentlyContinue | Select-Object -First 1; if($g){break}; Start-Sleep -Milliseconds 150 }
 $w=Win $g.Id; $null=Until $w '*MousePals?'; Snap $w '4.png'; Press $w 'Main'; Check (Until $w '* MousePals') 'bam Go thi bao xong'; Snap $w '5.png'; Press $w 'Main'; $null=$g.WaitForExit(5000)
 $left=@(Get-ChildItem $Dir -Recurse -Force | ForEach-Object Name); Check ("$left" -eq 'cua_toi.txt') "chi con file cua nguoi dung ($left)"; Check (-not (Test-Path $menu) -and -not (Test-Path $desk) -and -not (Test-Path $app)) 'het bieu tuong va muc trong Windows'
 Remove-Item "$Dir\cua_toi.txt"
 Check ((Quiet $Setup ('--im-lang --khong-bieu-tuong --tu-chay "--thu-muc='+$Dir+'"')) -eq 0 -and -not (Test-Path $desk)) 'cai im lang, khong bieu tuong'; Check ((Get-ItemProperty $run).MousePals -eq ('"'+$Dir+'\MousePals.exe" --an')) 'bat tu chay'
 Start-Process "$Dir\GoBo.exe" -ArgumentList '--go --im-lang'; Start-Sleep -Milliseconds 400; for($i=0;$i -lt 60 -and ((Get-Process MousePals-GoBo,GoBo -ErrorAction SilentlyContinue) -or (Test-Path $Dir));$i++){ Start-Sleep -Milliseconds 200 }; "        thu muc con: $(Test-Path $Dir), muc go con: $(Test-Path $app), tu chay: $((Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue).MousePals)"; Check (-not (Test-Path $Dir) -and -not (Test-Path $app) -and -not (Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue)) 'go im lang: sach ca thu muc va muc tu chay'
 if($MoApp){
  'mo app tu bo cai, roi go khi app dang chay'
  $p=Start-Process $Setup -PassThru -ArgumentList ('"--thu-muc='+$Dir+'"'); $w=Win $p.Id; $null=Until $w '*MousePals*'; Press $w 'Main'; $null=Until $w 'Xong*'; Press $w 'Main'; Check ($p.WaitForExit(15000)) 'bam Mo MousePals thi bo cai dong lai'
  Start-Sleep -Milliseconds 1500; $on=@(Get-Process MousePals -ErrorAction SilentlyContinue | ForEach-Object Path); Check ($on.Count -eq 1 -and $on[0] -eq "$Dir\MousePals.exe") 'chi con dung ban vua cai dang chay'
  Start-Process "$Dir\GoBo.exe" -ArgumentList '--go --im-lang'; Start-Sleep -Milliseconds 400; for($i=0;$i -lt 80 -and ((Get-Process MousePals-GoBo,GoBo -ErrorAction SilentlyContinue) -or (Test-Path $Dir));$i++){ Start-Sleep -Milliseconds 200 }
  Check (-not (Test-Path $Dir) -and -not (Test-Path $app) -and -not (Get-Process MousePals,MousePalsCanh -ErrorAction SilentlyContinue)) 'go khi dang chay: app tu thoat va sach thu muc'
 }
} finally {
 if($keep){ Set-ItemProperty $run MousePals $keep } ; $now=(Get-ItemProperty $run -Name MousePals -ErrorAction SilentlyContinue).MousePals; Check ($now -eq $keep) 'muc tu chay cua ban dang dung duoc tra lai'
 "cai dat: $script:bad hong"
}

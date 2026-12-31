# Thu chuyen tu DogCat sang MousePals: powershell -File tools\thu_doi_ten.ps1 -Cu <bo cai DogCat 1.1.0> -Xua <bo cai DogCat 1.0.1> -Moi <thu muc co hai bo cai moi> -Dir <thu muc thu> -Out <thu muc anh> [-GitHubThat]
# Lam dung nhu nguoi dung: bam nut Cap nhat trong DogCat 1.1.0, va mo bo cai moi khi dang co DogCat 1.0.1. -GitHubThat: chi thu nut Cap nhat, voi ban phat hanh that.
param([Parameter(Mandatory)][string]$Cu,[string]$Xua,[string]$Moi,[Parameter(Mandatory)][string]$Dir,[Parameter(Mandatory)][string]$Out,[switch]$GitHubThat)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Cam { [StructLayout(LayoutKind.Sequential)] struct R { public int L,T,Rr,B; } [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr d, uint f); [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 public static void Shot(IntPtr h, string f) { SetProcessDPIAware(); R r; GetWindowRect(h, out r); using (Bitmap b = new Bitmap(r.Rr-r.L, r.B-r.T)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr d = g.GetHdc(); PrintWindow(h, d, 2); g.ReleaseHdc(d); } b.Save(f); } } }
"@
$AE=[Windows.Automation.AutomationElement]; $run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; $un='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\'
$pg=[Environment]::GetFolderPath('Programs'); $dt=[Environment]::GetFolderPath('DesktopDirectory'); $old="$Dir\DogCat"; $new="$Dir\MousePals"; $temp=Join-Path ([IO.Path]::GetTempPath()) 'DogCat-CapNhat'
$script:bad=0; $hub=$null; $set='{"Pet": 3, "Size": 70, "TrayTip": true, "Sound": 0}'
function Check($ok,$what){ if($ok){"  dat   $what"}else{"  HONG  $what";$script:bad++} }
function Ver($f){ ((Get-Item $f).VersionInfo.FileVersion -split '\.')[0..2] -join '.' }
function Said($w){ $r=[Windows.Automation.TreeWalker]::ControlViewWalker.GetParent((El $w 'NewsGo')); @($r.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Last 3) -join ' / ' }
function El($w,$id){ $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition($AE::AutomationIdProperty,$id))) }
function Windows($procId){ $AE::RootElement.FindAll('Children',(New-Object Windows.Automation.PropertyCondition($AE::ProcessIdProperty,$procId))) }
function WinWith($procId,$id){ for($i=0;$i -lt 80;$i++){ foreach($w in (Windows $procId)){ if(El $w $id){return $w} }; Start-Sleep -Milliseconds 150 }; throw "khong thay cua so co $id" }
function Press($w,$id){ (El $w $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Until($w,$text){ for($i=0;$i -lt 100;$i++){ if((El $w 'Head').Current.Name -like $text){return $true}; Start-Sleep -Milliseconds 150 }; return $false }
function Snap($w,$n){ Start-Sleep -Milliseconds 500; [Cam]::Shot([IntPtr]$w.Current.NativeWindowHandle,(Join-Path $Out $n)) }
function At($name,$path){ @(Get-Process $name -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $path }) }
function RunOf($n){ (Get-ItemProperty $run -Name $n -ErrorAction SilentlyContinue).$n }
$sa=New-Object -ComObject Shell.Application; function Goal($l){ if(Test-Path $l){ $sa.Namespace((Split-Path $l)).ParseName((Split-Path $l -Leaf)).GetLink.Path } }
function Seed($setup,$where){ $p=Start-Process $setup -ArgumentList ('--im-lang --tu-chay "--thu-muc='+$where+'"') -PassThru -Wait; New-Item "$where\DuLieu" -ItemType Directory -Force | Out-Null; [IO.File]::WriteAllText("$where\DuLieu\caidat.json",$set); Set-Content "$where\DuLieu\dogcat.log" 'cu'
 Check ($p.ExitCode -eq 0 -and (Goal "$dt\DogCat.lnk") -eq "$where\DogCat.exe" -and (RunOf 'DogCat') -eq ('"'+$where+'\DogCat.exe" --an')) "da cai DogCat $(Ver "$where\DogCat.exe"), co bieu tuong va tu chay" }
function Moved($where,$from){
 $c=Get-Content "$where\DuLieu\caidat.json" -Raw | ConvertFrom-Json; Check ($c.Pet -eq 3 -and $c.Size -eq 70 -and $c.Sound -eq 0) 'giu nguyen con vat, co, tieng'
 $left=@(Get-ChildItem $where -Recurse -Force | Where-Object { $_.Name -like '*dogcat*' -or $_.Extension -in '.cu','.moi' } | ForEach-Object Name); Check (($from -eq $where -or -not (Test-Path $from)) -and -not $left.Count) "khong con file ten cu, khong sot file tam $left"
 Check ((Goal "$dt\MousePals.lnk") -eq "$where\MousePals.exe" -and (Goal "$pg\MousePals.lnk") -eq "$where\MousePals.exe" -and -not (Test-Path "$dt\DogCat.lnk") -and -not (Test-Path "$pg\DogCat.lnk")) 'bieu tuong da sang ten moi'
 Check ((RunOf 'MousePals') -eq ('"'+$where+'\MousePals.exe" --an') -and -not (RunOf 'DogCat')) 'muc tu chay da sang ten moi'
 Check ((Get-ItemProperty ($un+'MousePals')).InstallLocation -eq $where -and -not (Test-Path ($un+'DogCat'))) 'danh sach app cua Windows chi con MousePals' }
function Clean($where){ if(Test-Path "$where\GoBo.exe"){ Start-Process "$where\GoBo.exe" -ArgumentList '--go --im-lang'; Start-Sleep -Milliseconds 400; for($i=0;$i -lt 80 -and ((Get-Process DogCat-GoBo,MousePals-GoBo,GoBo -ErrorAction SilentlyContinue) -or (Test-Path $where));$i++){ Start-Sleep -Milliseconds 200 } } }
foreach($n in 'DogCat','MousePals'){ if((Test-Path ($un+$n)) -or (Test-Path "$pg\$n.lnk") -or (Test-Path "$dt\$n.lnk") -or (Get-Process $n -ErrorAction SilentlyContinue)){ throw "may dang cai hoac dang chay $n, khong thu de" } }
$keep=RunOf 'DogCat'; $keepNew=RunOf 'MousePals'; New-Item $Out -ItemType Directory -Force | Out-Null
try {
 'DogCat 1.1.0, bam nut Cap nhat'
 Seed $Cu $old; $src='--thu'
 if(-not $GitHubThat){
  $l=New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback,0); $l.Start(); $port=$l.LocalEndpoint.Port; $l.Stop()
  $hub=Start-Process (Join-Path $PSScriptRoot '..\ThuNghiem.exe') -ArgumentList ('maychu '+$port+' "'+$Moi+'\MousePals-Setup.exe" 100') -PassThru -WindowStyle Hidden; Start-Sleep -Milliseconds 900; $src="--nguon=http://127.0.0.1:$port/latest"

  $a=Start-Process "$old\DogCat.exe" -ArgumentList '--an' -PassThru; Start-Sleep -Milliseconds 1800
  New-Item $new -ItemType Directory | Out-Null; Set-Content "$new\MousePals.exe.config" 'cua ai do'; $lock=[IO.File]::Open("$new\MousePals.exe.config",'Open','Read','Read')
  $s=Start-Process "$Moi\DogCat-Setup.exe" -ArgumentList ('--im-lang --mo --khong-bieu-tuong "--thu-muc='+$old+'"') -PassThru
  for($i=0;$i -lt 100;$i++){ $box=Windows $s.Id | Select-Object -First 1; if($box){break}; Start-Sleep -Milliseconds 150 }
  Start-Sleep -Milliseconds 300; $say=@($box.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' '; $lock.Close(); Start-Sleep -Milliseconds 800
  Check ($say -match 'DogCat' -and $say -notmatch 'process cannot') "hong giua chung, bao: $($say -replace '\s+',' ')"
  $m=At 'DogCat' "$old\DogCat.exe"; Check ($m.Count -eq 1 -and $m[0].Id -ne $a.Id -and (Goal "$dt\DogCat.lnk") -and (RunOf 'DogCat') -and (Test-Path ($un+'DogCat'))) 'DogCat con nguyen va tu mo lai'
  $f=@(Get-ChildItem $new -Recurse -File | ForEach-Object Name); Check ("$f" -eq 'MousePals.exe.config' -and (Get-Content "$new\MousePals.exe.config") -eq 'cua ai do') "cho moi duoc don sach ($f)"
  if(-not $s.HasExited){ Stop-Process -Id $s.Id }; Remove-Item "$new\MousePals.exe.config"; if(Test-Path $new){ Remove-Item $new }
  Start-Process "$old\DogCat.exe" -ArgumentList '--thoat' -Wait; for($i=0;$i -lt 40 -and (At 'DogCat' "$old\DogCat.exe").Count;$i++){ Start-Sleep -Milliseconds 200 }
 }
 $a=Start-Process "$old\DogCat.exe" -ArgumentList $src -PassThru; $w=WinWith $a.Id 'TabSet'; (El $w 'TabSet').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 500
 $first=(El $w 'NewsGo').Current.Name; Press $w 'NewsGo'; for($i=0;$i -lt 100;$i++){ $b=(El $w 'NewsGo').Current; if($b.Name -ne $first -and $b.IsEnabled){break}; Start-Sleep -Milliseconds 150 }
 if($b.Name -eq $first){ throw "DogCat khong thay ban moi, app bao: $(Said $w)" }; Check $true "DogCat thay ban moi, nut doi sang '$($b.Name)'"; $t=[Diagnostics.Stopwatch]::StartNew(); Press $w 'NewsGo'; Check ($a.WaitForExit(60000)) 'DogCat tu thoat'
 for($i=0;$i -lt 100 -and -not (At 'MousePals' "$new\MousePals.exe").Count;$i++){ Start-Sleep -Milliseconds 150 }
 Check ((At 'MousePals' "$new\MousePals.exe").Count -eq 1 -and -not (Get-Process DogCat -ErrorAction SilentlyContinue)) "MousePals $(Ver "$new\MousePals.exe") tu mo, DogCat khong con chay ($([math]::Round($t.Elapsed.TotalSeconds,1)) giay)"
 Start-Sleep -Milliseconds 1500; Moved $new $old
 for($i=0;$i -lt 60 -and (Test-Path $temp);$i++){ Start-Sleep -Milliseconds 500 }; Check (-not (Test-Path $temp)) 'da don bo cai tai ve'; Start-Sleep -Seconds 2
 $log="$new\DuLieu\mousepals.log"; $txt=if(Test-Path $log){Get-Content $log -Raw}else{''}; Check (-not $txt) "nhat ky khong co loi $txt"; Clean $new; Check (-not (Test-Path $new)) 'go sach'
 if(-not $GitHubThat){
  'DogCat 1.0.1 dang chay, mo bo cai moi'
  Seed $Xua $old; $a=Start-Process "$old\DogCat.exe" -ArgumentList '--an' -PassThru; Start-Sleep -Milliseconds 1500
  $p=Start-Process "$Moi\MousePals-Setup.exe" -ArgumentList ('"--thu-muc='+$new+'"') -PassThru; $w=WinWith $p.Id 'Head'; Check (Until $w '*i sang MousePals') 'bo cai nhan ra DogCat'; Snap $w 'doi1.png'
  Press $w 'Main'; Check (Until $w 'Xong*') 'bam Cap nhat thi bao Xong'; Snap $w 'doi2.png'; Check ($a.WaitForExit(3000)) 'DogCat da thoat'; Moved $new $old
  Press $w 'Main'; $null=$p.WaitForExit(8000); Start-Sleep -Milliseconds 1200; Check ((At 'MousePals' "$new\MousePals.exe").Count -eq 1) 'bam Mo thi MousePals chay'; Clean $new; Check (-not (Test-Path $new)) 'go sach'
  'DogCat 1.0.1 cai o thu muc ten khac'
  $odd="$Dir\Con vat"; Seed $Xua $odd; $p=Start-Process "$Moi\DogCat-Setup.exe" -ArgumentList ('--im-lang "--thu-muc='+$odd+'"') -PassThru -Wait; Check ($p.ExitCode -eq 0) 'cai de tai cho'; Moved $odd $odd; Clean $odd; Check (-not (Test-Path $odd)) 'go sach'
 }
} finally {
 if($hub -and -not $hub.HasExited){ Stop-Process -Id $hub.Id }
 foreach($d in $old,$new,"$Dir\Con vat"){ Clean $d }
 foreach($x in @(@('DogCat',$keep),@('MousePals',$keepNew))){ if($x[1]){ Set-ItemProperty $run $x[0] $x[1] } elseif(RunOf $x[0]){ Remove-ItemProperty $run $x[0] } }
 Check ((RunOf 'DogCat') -eq $keep -and (RunOf 'MousePals') -eq $keepNew) 'muc tu chay co san duoc tra lai'; "doi ten: $script:bad hong"
}

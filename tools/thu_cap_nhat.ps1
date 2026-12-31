# Thu cap nhat that: powershell -File tools\thu_cap_nhat.ps1 -Cu <bo cai cu> -Moi <bo cai moi> -Dir <thu muc thu> -Out <thu muc anh>
# Cai ban cu vao thu muc rieng, dung may chu gia (ThuNghiem.exe maychu), bam nut trong app nhu nguoi dung, roi go sach.
param([Parameter(Mandatory)][string]$Cu,[string]$Moi,[Parameter(Mandatory)][string]$Dir,[Parameter(Mandatory)][string]$Out,[switch]$GitHubThat)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$app='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MousePals'; $temp=Join-Path ([IO.Path]::GetTempPath()) 'MousePals-CapNhat'; $AE=[Windows.Automation.AutomationElement]
$script:bad=0; $hub=$null
function Check($ok,$what){ if($ok){"  dat   $what"}else{"  HONG  $what";$script:bad++} }
function Ver($f){ ((Get-Item $f).VersionInfo.FileVersion -split '\.')[0..2] -join '.' }
function Said($w){ $r=[Windows.Automation.TreeWalker]::ControlViewWalker.GetParent((El $w 'NewsGo')); @($r.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Last 3) -join ' / ' }
function El($w,$id){ $w.FindFirst('Descendants',(New-Object Windows.Automation.PropertyCondition($AE::AutomationIdProperty,$id))) }
function Windows($procId){ $AE::RootElement.FindAll('Children',(New-Object Windows.Automation.PropertyCondition($AE::ProcessIdProperty,$procId))) }
function AppWin($procId){ for($i=0;$i -lt 80;$i++){ foreach($w in (Windows $procId)){ if(El $w 'TabSet'){return $w} }; Start-Sleep -Milliseconds 150 }; throw 'khong thay cua so MousePals' }
function Press($w,$id){ (El $w $id).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Mine { @(Get-Process MousePals -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$Dir\MousePals.exe" }) }
if((Test-Path $app) -or (Get-Process MousePals -ErrorAction SilentlyContinue)){ throw 'may dang cai hoac dang chay MousePals, khong thu de' }
$old=Ver $Cu
try {
 $null=Start-Process $Cu -ArgumentList ('--im-lang --khong-bieu-tuong "--thu-muc='+$Dir+'"') -PassThru -Wait; Check ((Ver "$Dir\MousePals.exe") -eq $old) "cai ban $old"
 New-Item "$Dir\DuLieu" -ItemType Directory -Force | Out-Null; [IO.File]::WriteAllText("$Dir\DuLieu\caidat.json",'{"Pet": 3, "Size": 70, "TrayTip": true, "Sound": 0}')
 $src=''
 if(-not $GitHubThat){
  $new=Ver $Moi; $l=New-Object Net.Sockets.TcpListener([Net.IPAddress]::Loopback,0); $l.Start(); $port=$l.LocalEndpoint.Port; $l.Stop()
  $hub=Start-Process (Join-Path $PSScriptRoot '..\ThuNghiem.exe') -ArgumentList ('maychu '+$port+' "'+$Moi+'" 100') -PassThru -WindowStyle Hidden; Start-Sleep -Milliseconds 900; $src="--nguon=http://127.0.0.1:$port/latest"

  'hong giua chung: mot file bi khoa'
  $a=Start-Process "$Dir\MousePals.exe" -ArgumentList '--an' -PassThru; Start-Sleep -Milliseconds 1800
  $lock=[IO.File]::Open("$Dir\MousePals.exe.config",'Open','Read','Read'); $s=Start-Process $Moi -ArgumentList ('--im-lang --mo --khong-bieu-tuong "--thu-muc='+$Dir+'"') -PassThru
  for($i=0;$i -lt 100;$i++){ $box=Windows $s.Id | Select-Object -First 1; if($box){break}; Start-Sleep -Milliseconds 150 }
  Start-Sleep -Milliseconds 300; $say=@($box.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' '; $lock.Close()
  Check ($say -match 'MousePals' -and $say -notmatch 'process cannot') "bao cho nguoi dung: $($say -replace '\s+',' ')"; Start-Sleep -Milliseconds 800
  Check ((Ver "$Dir\MousePals.exe") -eq $old -and (Ver "$Dir\MousePalsCanh.exe") -ne $null -and -not (Get-ChildItem $Dir -Recurse | Where-Object { $_.Extension -in '.cu','.moi' })) 'tra lai du ban cu, khong sot file tam'
  $m=Mine; Check ($m.Count -eq 1 -and $m[0].Id -ne $a.Id) 'ban cu tu mo lai'; if(-not $s.HasExited){ Stop-Process -Id $s.Id }
  Start-Process "$Dir\MousePals.exe" -ArgumentList '--thoat' -Wait; for($i=0;$i -lt 40 -and (Mine).Count;$i++){ Start-Sleep -Milliseconds 200 }
 }
 'bam nut Cap nhat trong app'
 $a=Start-Process "$Dir\MousePals.exe" -ArgumentList $(if($src){$src}else{'--thu'}) -PassThru; $w=AppWin $a.Id; (El $w 'TabSet').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 500
 $first=(El $w 'NewsGo').Current.Name; $t=[Diagnostics.Stopwatch]::StartNew(); Press $w 'NewsGo'; for($i=0;$i -lt 100;$i++){ $b=(El $w 'NewsGo').Current; if($b.Name -ne $first -and $b.IsEnabled){break}; Start-Sleep -Milliseconds 150 }
 if($b.Name -eq $first){ throw "khong thay ban moi, app bao: $(Said $w)" }; Check $true "nut doi tu '$first' sang '$($b.Name)' ($([math]::Round($t.Elapsed.TotalSeconds,1)) giay)"; $t=[Diagnostics.Stopwatch]::StartNew(); Press $w 'NewsGo'; Check ($a.WaitForExit(60000)) 'app cu tu thoat'
 for($i=0;$i -lt 80 -and -not (Mine).Count;$i++){ Start-Sleep -Milliseconds 150 }; $now=Ver "$Dir\MousePals.exe"
 Check ((Mine).Count -eq 1 -and $now -ne $old -and ($GitHubThat -or $now -eq $new)) "app tu mo lai, da la ban $now ($([math]::Round($t.Elapsed.TotalSeconds,1)) giay)"
 Check ((Get-ItemProperty $app).DisplayVersion -eq $now) 'danh sach app cua Windows ghi dung ban moi'
 Start-Sleep -Milliseconds 1500; $c=Get-Content "$Dir\DuLieu\caidat.json" -Raw | ConvertFrom-Json; Check ($c.Pet -eq 3 -and $c.Size -eq 70 -and $c.Sound -eq 0) 'giu nguyen con vat, co, tieng'
 Check (-not (Get-ChildItem $Dir -Recurse | Where-Object { $_.Extension -in '.cu','.moi' })) 'khong sot file tam'
 'ban moi tu hoi GitHub that sau 20 giay'
 for($i=0;$i -lt 60 -and (Test-Path $temp);$i++){ Start-Sleep -Milliseconds 500 }; Check (-not (Test-Path $temp)) 'da don bo cai tai ve'; Start-Sleep -Seconds 3
 $log="$Dir\DuLieu\mousepals.log"; $txt=if(Test-Path $log){Get-Content $log -Raw}else{''}; Check (-not $txt) "nhat ky khong co loi $txt"
} finally {
 if($hub -and -not $hub.HasExited){ Stop-Process -Id $hub.Id }
 if(Test-Path "$Dir\GoBo.exe"){ Start-Process "$Dir\GoBo.exe" -ArgumentList '--go --im-lang'; Start-Sleep -Milliseconds 400; for($i=0;$i -lt 80 -and ((Get-Process MousePals-GoBo,GoBo -ErrorAction SilentlyContinue) -or (Test-Path $Dir));$i++){ Start-Sleep -Milliseconds 200 } }
 Check (-not (Test-Path $Dir) -and -not (Test-Path $app)) 'go sach'; "cap nhat: $script:bad hong"
}

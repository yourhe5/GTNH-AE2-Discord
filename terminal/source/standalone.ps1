$ErrorActionPreference='Stop'
$test=Join-Path ([io.path]::GetTempPath()) ([guid]::NewGuid().ToString())
$empty=Join-Path $test '다운로드 폴더'
$local=Join-Path $test '캐시'
New-Item -ItemType Directory -Path $empty | Out-Null
Copy-Item ../full/METerminal.exe $empty
$source=(Resolve-Path ..).Path
Push-Location $empty
try{
 if((Get-ChildItem).Count -ne 1){throw 'folder'}
 $asm=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$empty/METerminal.exe"))
 $bundle=$asm.GetType('Bundle',$true)
 $dir=$bundle::Prepare($empty,$local,$asm)
 $files=@(Get-ChildItem "$dir/assets" -File)
 if($files.Count -ne 58){throw "assets count"}
 foreach($file in $files){
   if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$source/assets/$($file.Name)").Hash){throw $file.Name}
 }
 foreach($item in 'OC/me.lua','README.txt'){
   if((Get-FileHash "$dir/$item").Hash -ne (Get-FileHash "$source/$item").Hash){throw $item}
 }
 $stock=$asm.GetType('Stock',$true)
 $items=$stock::Parse([IO.File]::ReadAllBytes("$dir/assets/demo.tsv"))
 if($items.Count -ne 548){throw 'inventory'}
 'PASS single EXE / 60 embedded files / 548 demo entries'
 Remove-Item "$dir/assets/frame.png"
 [IO.File]::WriteAllText("$dir/assets/thumb.png",'bad')
 $null=$bundle::Prepare($empty,$local,$asm)
 foreach($name in 'frame.png','thumb.png'){
  if((Get-FileHash "$dir/assets/$name").Hash -ne (Get-FileHash "$source/assets/$name").Hash){throw $name}
 }
 'PASS missing frame and corrupt scrollbar repair'
 $app=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$source/METerminal.exe"))
 $b=$app.GetType('Bundle',$true)
 if($b::Prepare($empty,$local,$app) -ne $dir){throw 'upgrade'}
 if($b::Prepare($source,"$test/none",$app) -ne $source){throw 'old'}
 'PASS upgrade cache / previous installation'
}finally{Pop-Location;Remove-Item $test -Recurse -Force}

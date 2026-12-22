param([string]$framework='C:/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8')
$ErrorActionPreference='Stop'
$refs=[Microsoft.CodeAnalysis.MetadataReference[]](@('mscorlib','System','System.Core','System.Windows.Forms','System.Drawing','System.Security','System.Web','System.Web.Extensions','System.Net.Http','System.Xml','System.Runtime.Serialization')|ForEach-Object{[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile("$framework/$_.dll")})
foreach($variant in @('METerminal')){
 $source=Get-Content Terminal.cs -Raw -Encoding utf8
 $tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source)
 $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
 $c=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($variant,[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$refs,$options)
 $icon=[IO.File]::OpenRead("$pwd/GTNH.ico")
 $res=$c.CreateDefaultWin32Resources($true,$false,$null,$icon)
 $out=[IO.File]::Create("$pwd/../$variant.exe")
 $result=$c.Emit($out,$null,$null,$res)
 $out.Dispose();$res.Dispose()
 if(!$result.Success){$result.Diagnostics|Where-Object Severity -eq Error|ForEach-Object ToString;exit 1}
 $items=@(Get-ChildItem ../assets -File | Where-Object Name -NotIn @('positions.txt','sample.png') | ForEach-Object {"assets/"+$_.Name})+@('OC/me.lua','README.txt')
 if($items.Count -ne 60){throw "unexpected count $($items.Count)"}
 $buffer=[IO.MemoryStream]::new()
 $writer=[IO.BinaryWriter]::new($buffer)
 $writer.Write([int]$items.Count)
 foreach($item in $items){
   $data=[IO.File]::ReadAllBytes((Resolve-Path "../$item"))
   $writer.Write([string]$item)
   $writer.Write([int]$data.Length)
   $writer.Write([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($data)).ToLowerInvariant())
   $writer.Write([byte[]]$data)
 }
 $writer.Flush()
 $pack=$buffer.ToArray()
 $writer.Dispose()
 $provider=[Func[IO.Stream]]{return [IO.MemoryStream]::new($pack,$false)}
 $embedded=[Microsoft.CodeAnalysis.ResourceDescription]::new("ME.pack",$provider,$false)
 [IO.Directory]::CreateDirectory("$pwd/../full")|Out-Null
 $icon.Position=0
 $res=$c.CreateDefaultWin32Resources($true,$false,$null,$icon)
 $out=[IO.File]::Create("$pwd/../full/$variant.exe")
 $result=$c.Emit($out,$null,$null,$res,[Microsoft.CodeAnalysis.ResourceDescription[]]@($embedded))
 $out.Dispose();$res.Dispose();$icon.Dispose()
 if(!$result.Success){$result.Diagnostics|ForEach-Object ToString;exit 1}
 "$variant built"
}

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
 $out.Dispose();$icon.Dispose();$res.Dispose()
 if(!$result.Success){$result.Diagnostics|Where-Object Severity -eq Error|ForEach-Object ToString;exit 1}
 "$variant built"
}

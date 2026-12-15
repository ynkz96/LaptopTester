using namespace Microsoft.CodeAnalysis
using namespace Microsoft.CodeAnalysis.CSharp
param([switch]$Test)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$out = [IO.Directory]::CreateDirectory("$root\bin").FullName
$fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
[MetadataReference[]]$refs = 'mscorlib','System','System.Core','System.Data','System.Management','System.Drawing','System.Windows.Forms','System.Xml','System.Xml.Linq','System.Numerics','System.IO.Compression','Microsoft.CSharp' | ForEach-Object { [MetadataReference]::CreateFromFile("$fw\$_.dll") }
$ver = ([xml](Get-Content -Raw "$root\LaptopTester.csproj")).Project.PropertyGroup.Version
[SyntaxTree[]]$trees = Get-ChildItem "$root\src" -Recurse -Filter *.cs | ForEach-Object { [CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($_.FullName), $null, $_.Name) }
$trees += [CSharpSyntaxTree]::ParseText("[assembly:System.Reflection.AssemblyVersion(""$ver.0"")][assembly:System.Reflection.AssemblyProduct(""LaptopTester"")] [assembly:System.Runtime.Versioning.TargetFramework("".NETFramework,Version=v4.7.2"")]")
$opt = [CSharpCompilationOptions]::new([OutputKind]::WindowsApplication).WithOptimizationLevel([OptimizationLevel]::Release).WithDeterministic($true)
$name = 'LaptopTester'
if ($Test) {
    $name='Checks'
    $trees += [CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText("$root\checks\Checks.cs.txt"),$null,'Checks.cs.txt')
    $opt = $opt.WithOutputKind([OutputKind]::ConsoleApplication).WithMainTypeName('LaptopTester.Checks')
}
$c = [CSharpCompilation]::Create($name, $trees, $refs, $opt)
$ms = [IO.MemoryStream]::new()
$m = if (!$Test) { [IO.File]::OpenRead("$root\app.manifest") }
$i = [IO.File]::OpenRead("$root\icon.ico")
try {
    $win = $c.CreateDefaultWin32Resources($true,$false,$m,$i)
    [ResourceDescription[]]$resources = [ResourceDescription]::new("gpu.html",[Func[IO.Stream]]{[IO.File]::OpenRead("$root\src\Perf\gpu.html")},$true)
    $result = $c.Emit($ms,$null,$null,$win,$resources,$null,[Threading.CancellationToken]::None)
    $result.Diagnostics | Where-Object Severity -in 'Error','Warning' | ForEach-Object ToString
    if (!$result.Success) { throw 'Build failed' }
    [IO.File]::WriteAllBytes("$out\$name.exe",$ms.ToArray())
    "$name.exe ($($ms.Length) bytes)"
} finally { if ($m) { $m.Dispose() }; $i.Dispose(); $ms.Dispose(); if ($win) { $win.Dispose() } }

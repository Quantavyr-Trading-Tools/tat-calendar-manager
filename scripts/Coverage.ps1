# Invoked by Build.ps1. Instrument copies of release methods only in the test executable.
# Requires PowerShell 7 with its bundled Roslyn parser.
function New-CoverageSources($Files, $Folder) {
    $items = [Collections.Generic.List[object]]::new()
    $output = Join-Path $Folder 'instrumented'
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    foreach ($path in $Files) {
        $text = [IO.File]::ReadAllText($path)
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($text)
        $methods = $tree.GetRoot().DescendantNodes() | Where-Object {
            ($_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax] -or
             $_ -is [Microsoft.CodeAnalysis.CSharp.Syntax.ConstructorDeclarationSyntax]) -and $_.Body
        } | Sort-Object SpanStart -Descending
        foreach ($method in $methods) {
            $id = $items.Count
            $items.Add([pscustomobject]@{
                id=$id; file=[IO.Path]::GetFileName($path); name=$method.Identifier.ValueText
                line=1+$method.GetLocation().GetLineSpan().StartLinePosition.Line
            })
            $text = $text.Insert($method.Body.OpenBraceToken.Span.End, " global::TestProbe.Hit($id); ")
        }
        $dest = Join-Path $output ([IO.Path]::GetFileName($path))
        [IO.File]::WriteAllText($dest, $text)
        $dest
    }
    if (!$items.Count) { throw 'No methods found' }
    $items | ConvertTo-Json | Set-Content (Join-Path $output 'methods.json')
    $probe = Join-Path $output 'TestProbe.cs'
    @"
internal static class TestProbe {
    static readonly int[] hits = new int[$($items.Count)];
    static TestProbe() {
        System.AppDomain.CurrentDomain.ProcessExit += delegate {
            var path = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory,
                "instrumented", "hits-" + System.Diagnostics.Process.GetCurrentProcess().Id + ".txt");
            System.IO.File.WriteAllText(path, string.Join(",", hits));
        };
    }
    internal static void Hit(int id) { System.Threading.Interlocked.Exchange(ref hits[id], 1); }
}
"@ | Set-Content $probe
    $probe
}

function Write-CoverageResult($Folder, $ProcessId) {
    $output = Join-Path $Folder 'instrumented'
    $items = Get-Content (Join-Path $output 'methods.json') -Raw | ConvertFrom-Json
    $hits = (Get-Content (Join-Path $output "hits-$ProcessId.txt") -Raw).Split(',')
    if ($items.Count -ne $hits.Count) { throw 'Incomplete method coverage' }
    $missed = @($items | Where-Object { $hits[$_.id] -eq '0' })
    $count = $items.Count - $missed.Count
    $result = [ordered]@{
        metric='Method entry, main test process'; covered=$count; total=$items.Count
        percent=[math]::Round(100*$count/$items.Count,2); missed=$missed
    }
    $result | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $Folder 'coverage.json')
    Write-Host "Method coverage: $count of $($items.Count) ($($result.percent)%)"
    if (!$count) { throw 'Coverage probe did not run' }
}

#Requires -Version 7.0
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$binary = Join-Path $root 'build/desktop/TAT-Calendar-Manager.exe'
$distribution = Join-Path $root 'dist/desktop'
$allowedAssemblies = @(
    'mscorlib', 'PresentationCore', 'PresentationFramework', 'System', 'System.Core',
    'System.Runtime.Serialization', 'System.Xaml', 'WindowsBase'
)
$allowedWindowsImports = @('kernel32.dll', 'winsqlite3.dll')
$components = [System.Collections.Generic.List[object]]::new()

# Hash and inspect the same open binary without loading the assembly.
$stream = [IO.File]::OpenRead($binary)
try {
    $appHash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash.ToLowerInvariant()
    $stream.Position = 0
    $pe = [System.Reflection.PortableExecutable.PEReader]::new(
        $stream, [System.Reflection.PortableExecutable.PEStreamOptions]::LeaveOpen
    )
    try {
        $reader = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        $assembly = $reader.GetAssemblyDefinition()
        if ($reader.GetString($assembly.Name) -cne 'TAT-Calendar-Manager' -or $assembly.Version.Revision -ne 0) {
            throw 'Unexpected desktop assembly identity or version.'
        }
        $version = $assembly.Version.ToString(3)

        foreach ($handle in $reader.AssemblyReferences) {
            $reference = $reader.GetAssemblyReference($handle)
            $name = $reader.GetString($reference.Name)
            if ($name -cnotin $allowedAssemblies) {
                throw "Unexpected managed dependency: $name"
            }
            $identityVersion = $reference.Version.ToString()
            $components.Add([ordered]@{
                'bom-ref' = "assembly:${name}@${identityVersion}"
                type = 'library'
                name = $name
                version = $identityVersion
                description = 'Referenced .NET Framework assembly identity version.'
            })
        }

        $windowsImports = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        foreach ($handle in $reader.MethodDefinitions) {
            $method = $reader.GetMethodDefinition($handle)
            if ($method.Attributes -band [System.Reflection.MethodAttributes]::PinvokeImpl) {
                $module = $reader.GetModuleReference($method.GetImport().Module)
                $name = $reader.GetString($module.Name).ToLowerInvariant()
                if ($name -cnotin $allowedWindowsImports) {
                    throw "Unexpected native dependency: $name"
                }
                [void]$windowsImports.Add($name)
            }
        }
        foreach ($name in $windowsImports) {
            $components.Add([ordered]@{
                'bom-ref' = "windows:$name"
                type = 'library'
                name = $name
                description = 'Windows system library referenced by P/Invoke. The installed version depends on Windows.'
            })
        }
    } finally {
        $pe.Dispose()
    }
} finally {
    $stream.Dispose()
}

$componentsInOrder = @($components | Sort-Object -Property { $_['bom-ref'] })
$appRef = "app:TAT-Calendar-Manager@$version"
$sbom = [ordered]@{
    bomFormat = 'CycloneDX'
    specVersion = '1.5'
    version = 1
    metadata = @{
        component = [ordered]@{
            'bom-ref' = $appRef
            type = 'application'
            name = 'TAT Calendar Manager'
            version = $version
            hashes = @(@{ alg = 'SHA-256'; content = $appHash })
            licenses = @(@{ license = @{ id = 'MIT' } })
            properties = @(@{
                name = 'tcm:sbom:scope'
                value = 'Direct assembly references and Windows P/Invoke dependencies in the compiled application.'
            })
        }
    }
    components = $componentsInOrder
    dependencies = @(@{
        ref = $appRef
        dependsOn = @($componentsInOrder | ForEach-Object { $_['bom-ref'] })
    })
}

New-Item -ItemType Directory -Force -Path $distribution | Out-Null
$filename = "TAT-Calendar-Manager-$version.cdx.json"
$output = Join-Path $distribution $filename
$sbom | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $output -Encoding utf8NoBOM
$hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $filename" | Set-Content -LiteralPath "$output.sha256" -Encoding ascii
Write-Output $output

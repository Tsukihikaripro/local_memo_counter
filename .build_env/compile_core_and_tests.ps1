$ErrorActionPreference = "Stop"
$root = "c:\Users\Brick\Documents\local_counter"
$buildEnv = "$root\.build_env"
$env:TEMP = "$buildEnv\temp"
$env:TMP = "$buildEnv\temp"
$env:DOTNET_CLI_HOME = "$buildEnv\dotnet_home"
$env:APPDATA = "$buildEnv\appdata"
$env:LOCALAPPDATA = "$buildEnv\localappdata"
New-Item -ItemType Directory -Force -Path $env:TEMP, $env:DOTNET_CLI_HOME, $env:APPDATA, $env:LOCALAPPDATA, "$root\app", "$root\src\MemoCounter.App\Assets" | Out-Null

# Stop any running MemoCounter or dotnet MemoCounter.App process before overwriting binaries
Get-Process -Name "MemoCounter" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Get-Process -Name "dotnet" -ErrorAction SilentlyContinue | Where-Object {
    try { $_.Modules.FileName -match "MemoCounter" } catch { $true }
} | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
Add-Type -TypeDefinition "public static class RoslynBootstrap {}" -ErrorAction SilentlyContinue

$globalUsingsPath = "$buildEnv\shims\GlobalUsings.g.cs"
Set-Content -Path $globalUsingsPath -Value @"
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
"@

$net8Dir = "C:\Program Files\dotnet\shared\Microsoft.NETCore.App\8.0.26"
$desktop8Dir = "C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App\8.0.26"
$fw4Dir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

function Invoke-RoslynCompile {
    param(
        [string]$AssemblyName,
        [string]$OutputPath,
        [string[]]$SourceFiles,
        [string[]]$ExtraReferences = @(),
        [switch]$IncludeWindowsDesktop,
        [switch]$UseNetFramework4,
        [string]$IconPath = "",
        [Microsoft.CodeAnalysis.OutputKind]$OutputKind = [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary
    )

    $parseOptions = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::Latest)
    $syntaxTrees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
    foreach ($file in $SourceFiles) {
        $code = [System.IO.File]::ReadAllText($file)
        $tree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code, $parseOptions, $file)
        $syntaxTrees.Add($tree)
    }

    $refs = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
    if ($UseNetFramework4) {
        foreach ($dll in @("mscorlib.dll", "System.dll", "System.Core.dll")) {
            $full = Join-Path $fw4Dir $dll
            if (Test-Path $full) {
                $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($full))
            }
        }
    } else {
        $coreDlls = @(
            "System.Private.CoreLib.dll",
            "System.Private.Uri.dll",
            "System.Runtime.dll",
            "System.Console.dll",
            "System.Collections.dll",
            "System.Collections.Specialized.dll",
            "System.Collections.Concurrent.dll",
            "System.IO.Compression.dll",
            "System.Linq.dll",
            "System.Text.Json.dll",
            "System.Text.RegularExpressions.dll",
            "System.ObjectModel.dll",
            "System.ComponentModel.Primitives.dll",
            "System.ComponentModel.TypeConverter.dll",
            "System.ComponentModel.EventBasedAsync.dll",
            "System.ComponentModel.dll",
            "System.Memory.dll",
            "System.Threading.dll",
            "System.Threading.Thread.dll",
            "System.Threading.Tasks.dll",
            "System.Diagnostics.Process.dll",
            "System.Runtime.InteropServices.dll",
            "Microsoft.Win32.Primitives.dll",
            "Microsoft.Win32.Registry.dll",
            "netstandard.dll"
        )
        foreach ($dll in $coreDlls) {
            $full = Join-Path $net8Dir $dll
            if (Test-Path $full) {
                $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($full))
            }
        }

        if ($IncludeWindowsDesktop) {
            $desktopDlls = @(
                "PresentationFramework.dll",
                "PresentationCore.dll",
                "WindowsBase.dll",
                "System.Xaml.dll",
                "System.Windows.Forms.dll",
                "System.Windows.Forms.Primitives.dll",
                "System.Drawing.Common.dll",
                "System.Drawing.Primitives.dll",
                "DirectWriteForwarder.dll",
                "UIAutomationTypes.dll",
                "UIAutomationProvider.dll"
            )
            foreach ($dll in $desktopDlls) {
                $full = Join-Path $desktop8Dir $dll
                if (Test-Path $full) {
                    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($full))
                }
            }
        }
    }

    foreach ($ext in $ExtraReferences) {
        $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($ext))
    }

    $compOptions = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new($OutputKind).
        WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).
        WithNullableContextOptions([Microsoft.CodeAnalysis.NullableContextOptions]::Enable)

    if ($UseNetFramework4 -and $OutputKind -ne [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary) {
        $compOptions = $compOptions.WithPlatform([Microsoft.CodeAnalysis.Platform]::AnyCpu)
    }

    $compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(
        $AssemblyName,
        $syntaxTrees,
        $refs,
        $compOptions
    )

    $win32ResStream = $null
    $icoStream = $null
    if (-not [string]::IsNullOrWhiteSpace($IconPath) -and (Test-Path $IconPath)) {
        $icoStream = [System.IO.File]::OpenRead($IconPath)
        $win32ResStream = $compilation.CreateDefaultWin32Resources($true, $false, $null, $icoStream)
    }

    $fs = $null
    try {
        $fs = [System.IO.File]::Create($OutputPath)
    } catch {
        $staleBackup = Join-Path $env:TEMP ("$(Split-Path $OutputPath -Leaf)." + [Guid]::NewGuid().ToString("N") + ".old")
        [System.IO.File]::Move($OutputPath, $staleBackup)
        $fs = [System.IO.File]::Create($OutputPath)
    }
    try {
        $emitResult = $compilation.Emit($fs, $null, $null, $win32ResStream, $null, $null, [System.Threading.CancellationToken]::None)
    } finally {
        $fs.Dispose()
        if ($null -ne $win32ResStream) { $win32ResStream.Dispose() }
        if ($null -ne $icoStream) { $icoStream.Dispose() }
    }

    if (-not $emitResult.Success) {
        foreach ($diag in $emitResult.Diagnostics) {
            if ($diag.Severity -eq [Microsoft.CodeAnalysis.DiagnosticSeverity]::Error) {
                Write-Error $diag.ToString()
            }
        }
        throw "Compilation failed for $AssemblyName"
    }
    Write-Host "[OK] Compiled $AssemblyName -> $OutputPath"
}

# 1. Compile Microsoft.Data.Sqlite.dll
$sqliteDll = "$root\app\Microsoft.Data.Sqlite.dll"
Invoke-RoslynCompile -AssemblyName "Microsoft.Data.Sqlite" -OutputPath $sqliteDll -SourceFiles @("$buildEnv\shims\Microsoft.Data.Sqlite.cs")

# 2. Compile CommunityToolkit.Mvvm.dll
$mvvmDll = "$root\app\CommunityToolkit.Mvvm.dll"
Invoke-RoslynCompile -AssemblyName "CommunityToolkit.Mvvm" -OutputPath $mvvmDll -SourceFiles @("$buildEnv\shims\CommunityToolkit.Mvvm.cs") -IncludeWindowsDesktop

# 3. Compile MemoCounter.Core.dll from src/MemoCounter.Core/**/*.cs
$coreSources = @($globalUsingsPath) + (Get-ChildItem "$root\src\MemoCounter.Core" -Filter "*.cs" -Recurse | Select-Object -ExpandProperty FullName)
$coreDll = "$root\app\MemoCounter.Core.dll"
Invoke-RoslynCompile -AssemblyName "MemoCounter.Core" -OutputPath $coreDll -SourceFiles $coreSources -ExtraReferences @($sqliteDll)

# 4. Compile MemoCounter.Core.Tests.dll from tests/MemoCounter.Core.Tests/**/*.cs
$testSources = @($globalUsingsPath, "$buildEnv\shims\XunitAndTestRunner.cs") + (Get-ChildItem "$root\tests\MemoCounter.Core.Tests" -Filter "*.cs" -Recurse | Select-Object -ExpandProperty FullName)
$testsDll = "$root\app\MemoCounter.Core.Tests.dll"
Invoke-RoslynCompile -AssemblyName "MemoCounter.Core.Tests" -OutputPath $testsDll -SourceFiles $testSources -ExtraReferences @($sqliteDll, $coreDll) -OutputKind ([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication)

$coreRuntimeConfig = @"
{
  "runtimeOptions": {
    "tfm": "net8.0",
    "framework": {
      "name": "Microsoft.NETCore.App",
      "version": "8.0.26"
    }
  }
}
"@
Set-Content -Path "$root\app\MemoCounter.Core.Tests.runtimeconfig.json" -Value $coreRuntimeConfig

$desktopRuntimeConfig = @"
{
  "runtimeOptions": {
    "tfm": "net8.0-windows",
    "rollForward": "LatestMinor",
    "framework": {
      "name": "Microsoft.WindowsDesktop.App",
      "version": "8.0.26"
    }
  }
}
"@
Set-Content -Path "$root\app\MemoCounter.App.runtimeconfig.json" -Value $desktopRuntimeConfig

# 5. Compile MemoCounter.App.dll (WindowsApplication) and generate MemoCounter.ico
$vmSources = Get-ChildItem "$root\src\MemoCounter.App\ViewModels" -Filter "*.cs" | Select-Object -ExpandProperty FullName
$appSources = @($globalUsingsPath) + $vmSources + @("$root\src\MemoCounter.App\MemoCounterDesktopApp.cs", "$root\src\MemoCounter.App\UiText.cs")
$appDll = "$root\app\MemoCounter.App.dll"
$icoPath = "$root\app\MemoCounter.ico"

Invoke-RoslynCompile -AssemblyName "MemoCounter.App" -OutputPath $appDll -SourceFiles $appSources -ExtraReferences @($sqliteDll, $mvvmDll, $coreDll) -IncludeWindowsDesktop -OutputKind ([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)

& "C:\Program Files\dotnet\dotnet.exe" $appDll --generate-icons

# Re-emit MemoCounter.App.dll with the generated Win32 icon resource
Invoke-RoslynCompile -AssemblyName "MemoCounter.App" -OutputPath $appDll -SourceFiles $appSources -ExtraReferences @($sqliteDll, $mvvmDll, $coreDll) -IncludeWindowsDesktop -IconPath $icoPath -OutputKind ([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)

# 6. Compile native MemoCounter.exe launcher in root and app/ with OutputKind.WindowsApplication and win32IconStream
Invoke-RoslynCompile -AssemblyName "MemoCounter" -OutputPath "$root\MemoCounter.exe" -SourceFiles @("$buildEnv\shims\NativeExeLauncher.cs") -UseNetFramework4 -IconPath $icoPath -OutputKind ([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)
Invoke-RoslynCompile -AssemblyName "MemoCounter" -OutputPath "$root\app\MemoCounter.exe" -SourceFiles @("$buildEnv\shims\NativeExeLauncher.cs") -UseNetFramework4 -IconPath $icoPath -OutputKind ([Microsoft.CodeAnalysis.OutputKind]::WindowsApplication)

Write-Host "[OK] Compiled Windows GUI executables with embedded icon: $root\MemoCounter.exe and $root\app\MemoCounter.exe"

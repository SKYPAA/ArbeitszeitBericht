# Compiles the pixel shaders in ArbeitszeitBericht\Effects\*.fx to ps_3_0 bytecode (*.ps) with the
# D3D compiler that ships with Windows (d3dcompiler_47.dll) - no Windows SDK needed. The .ps files
# are committed and built into the assembly as WPF Resources, so a normal build never runs this;
# run it after changing a .fx file:
#
#   powershell -NoProfile -File tools\CompileShaders.ps1
#
param([string]$EffectsDir = (Join-Path $PSScriptRoot '..\ArbeitszeitBericht\Effects'))

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class D3DC
{
    [ComImport, Guid("8BA5FB08-5195-40e2-AC58-0D989C3A0102"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ID3DBlob
    {
        [PreserveSig] IntPtr GetBufferPointer();
        [PreserveSig] UIntPtr GetBufferSize();
    }

    [DllImport(@"C:\Windows\System32\d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
    private static extern int D3DCompile(
        [MarshalAs(UnmanagedType.LPStr)] string src, UIntPtr srcSize,
        [MarshalAs(UnmanagedType.LPStr)] string sourceName,
        IntPtr defines, IntPtr include,
        [MarshalAs(UnmanagedType.LPStr)] string entry,
        [MarshalAs(UnmanagedType.LPStr)] string target,
        uint flags1, uint flags2, out IntPtr code, out IntPtr errors);

    public static byte[] Compile(string source, string name, string entry, string target, out string messages)
    {
        IntPtr code, errors;
        int hr = D3DCompile(source, (UIntPtr)source.Length, name, IntPtr.Zero, IntPtr.Zero, entry, target,
            1u << 15 /* D3DCOMPILE_OPTIMIZATION_LEVEL3 */, 0, out code, out errors);

        messages = "";
        if (errors != IntPtr.Zero)
        {
            var eb = (ID3DBlob)Marshal.GetObjectForIUnknown(errors);
            messages = Marshal.PtrToStringAnsi(eb.GetBufferPointer(), (int)(ulong)eb.GetBufferSize());
        }
        if (hr < 0 || code == IntPtr.Zero) return null;

        var cb = (ID3DBlob)Marshal.GetObjectForIUnknown(code);
        var bytes = new byte[(int)(ulong)cb.GetBufferSize()];
        Marshal.Copy(cb.GetBufferPointer(), bytes, 0, bytes.Length);
        return bytes;
    }
}
"@

$failed = $false
foreach ($fx in Get-ChildItem $EffectsDir -Filter *.fx) {
    $source = [IO.File]::ReadAllText($fx.FullName)
    $messages = ''
    $bytes = [D3DC]::Compile($source, $fx.Name, 'main', 'ps_3_0', [ref]$messages)
    if ($messages.Trim()) { Write-Host $messages.Trim() }
    if (-not $bytes) { Write-Host "FAILED: $($fx.Name)" -ForegroundColor Red; $failed = $true; continue }
    $out = [IO.Path]::ChangeExtension($fx.FullName, '.ps')
    [IO.File]::WriteAllBytes($out, $bytes)
    Write-Host "$($fx.Name) -> $([IO.Path]::GetFileName($out)) ($($bytes.Length) bytes)"
}
if ($failed) { exit 1 }

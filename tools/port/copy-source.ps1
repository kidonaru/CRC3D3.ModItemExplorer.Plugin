<#
.SYNOPSIS
    移植元の .cs を、指定コミットの中身のまま src/ へ写し、写したファイルのバイト列を確かめる。

.DESCRIPTION
    移植元の source/COM3D2.ModItemExplorer.Plugin/ にある .cs (サブモジュール MTEUtils を除く) を、
    そこからの相対パスのまま src/ に書く。中身は作業ツリーではなく git のコミットから取るので、
    改行コードの変換を受けない。
    書いた後に、各ファイルを読み直して git show <Commit>:<パス> の出力と比べる。
    一致しないファイルがあれば終了コード 1 で終わる。

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\port\copy-source.ps1
#>
param(
    [string]$SourceRepo = 'W:\COM3D2_5\work\COM3D2.ModItemExplorer.Plugin',
    [string]$Commit = '481f99a'
)

$ErrorActionPreference = 'Stop'

$RepoDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$SourcePrefix = 'source/COM3D2.ModItemExplorer.Plugin/'
$DestDir = Join-Path $RepoDir 'src'

<# git の標準出力をバイト列のまま返す。終了コードが 0 でなければ throw。 #>
function Invoke-GitBytes([string[]]$gitArgs) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $psi.Arguments = (@('-C', "`"$SourceRepo`"") + $gitArgs) -join ' '
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($psi)
    $buffer = New-Object System.IO.MemoryStream
    $stderrTask = $process.StandardError.ReadToEndAsync()
    $process.StandardOutput.BaseStream.CopyTo($buffer)
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) {
        throw "git $($psi.Arguments) が失敗しました: $($stderrTask.Result)"
    }
    return ,$buffer.ToArray()
}

$listing = [System.Text.Encoding]::UTF8.GetString((Invoke-GitBytes @('ls-tree', '-r', '--name-only', '-z', $Commit, '--', $SourcePrefix)))
$paths = @($listing.Split([char]0) |
    Where-Object { $_ -like '*.cs' -and $_ -notlike "${SourcePrefix}MTEUtils/*" })
if ($paths.Count -eq 0) { throw "$Commit に $SourcePrefix の .cs が見つかりません" }

foreach ($path in $paths) {
    $relative = $path.Substring($SourcePrefix.Length)
    $dest = Join-Path $DestDir $relative
    [System.IO.Directory]::CreateDirectory((Split-Path -Parent $dest)) | Out-Null
    [System.IO.File]::WriteAllBytes($dest, (Invoke-GitBytes @('cat-file', 'blob', "`"${Commit}:$path`"")))
}

$mismatches = @()
foreach ($path in $paths) {
    $dest = Join-Path $DestDir $path.Substring($SourcePrefix.Length)
    $expected = Invoke-GitBytes @('show', "`"${Commit}:$path`"")
    $actual = [System.IO.File]::ReadAllBytes($dest)
    if (-not [System.Linq.Enumerable]::SequenceEqual([byte[]]$expected, [byte[]]$actual)) {
        $mismatches += $path
    }
}

if ($mismatches.Count -gt 0) {
    Write-Host "移植元と一致しないファイルが $($mismatches.Count) 件あります:"
    $mismatches | ForEach-Object { Write-Host "  $_" }
    exit 1
}
Write-Host "$($paths.Count) ファイルを $Commit から写し、バイト列が一致することを確かめました"

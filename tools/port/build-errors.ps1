<#
.SYNOPSIS
    プラグインをビルドし、C# のエラーを見つからない名前ごとにまとめて tools/port/build-errors.txt に書く。

.DESCRIPTION
    移植の途中 (docs/port-plan.md の 6 節 a から c) はビルドが通らないので、エラーの一覧で進み具合を確かめる。
    csc は宣言のエラーがあるとメソッドの中身のエラーを出さないので、dotnet build からは csc の引数だけを取り、
    diagnostics/ の PortDiagnostics (Roslyn) で全部のエラーを出す。
    見つからない名前のエラー (CS0103、CS0117、CS0234、CS0246、CS0426、CS1061) は名前を次のように取り、それ以外はメッセージでまとめる。
      - 「'T' does not contain a definition for 'M'」は T.M
      - CS0234 は「名前空間.名前」
      - それ以外はメッセージの最初の '...'
    MTEUtils サブモジュールで宣言されている型とそのメンバー、MTEUtils の拡張メソッドは「まだリンクしていない MTEUtils」に分ける。
    書く前に HEAD の build-errors.txt と比べ、新しく出た名前と件数が増えた名前があれば一覧にして終了コード 1 で終わる。

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools\port\build-errors.ps1 -GameDir "D:\CRC 3D 3"
#>
param(
    [string]$GameDir = $env:GAME_DIR
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrEmpty($GameDir)) { throw 'GameDir が未設定です。-GameDir か GAME_DIR 環境変数で指定してください' }

$RepoDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$OutFile = Join-Path $PSScriptRoot 'build-errors.txt'
$SrcDir = (Join-Path $RepoDir 'src') + '\'

$mteTypes = @{}
$mteExtensions = @{}
foreach ($file in Get-ChildItem (Join-Path $RepoDir 'MTEUtils') -Filter '*.cs') {
    $text = [System.IO.File]::ReadAllText($file.FullName)
    foreach ($m in [regex]::Matches($text, '\b(?:class|struct|enum|interface|delegate\s+\S+)\s+(\w+)')) {
        $mteTypes[$m.Groups[1].Value] = $true
    }
    foreach ($m in [regex]::Matches($text, '\bstatic\s+[\w<>\[\],. ]+?\s(\w+)\s*(?:<[^>(]*>)?\s*\(\s*this\s')) {
        $mteExtensions[$m.Groups[1].Value] = $true
    }
}
$nameCodes = @('CS0103', 'CS0117', 'CS0234', 'CS0246', 'CS0426', 'CS1061')

$argsFile = Join-Path $RepoDir 'obj\port-csc-args.txt'
if (Test-Path $argsFile) { Remove-Item $argsFile }
& dotnet build (Join-Path $RepoDir 'CRC3D3.ModItemExplorer.Plugin.csproj') -t:Rebuild "-p:GameDir=$GameDir" `
    '-p:ProvideCommandLineArgs=true' '-p:SkipCompilerExecution=true' `
    "-p:CustomAfterMicrosoftCommonTargets=$(Join-Path $PSScriptRoot 'csc-args.targets')" "-p:PortCscArgsFile=$argsFile" `
    -nologo -tl:off -v:q | Out-Null
if (-not (Test-Path $argsFile)) { throw "csc の引数を書き出せませんでした: $argsFile" }

$buildOutput = & dotnet run --project (Join-Path $PSScriptRoot 'diagnostics') -c Release -- $argsFile $RepoDir
if ($LASTEXITCODE -ne 0) { $buildOutput | Write-Host; throw 'PortDiagnostics が失敗しました' }

$errorPattern = '^(?:(?<file>.+?)\((?<line>\d+),(?<col>\d+)\): )?error (?<code>CS\d+): (?<msg>.+)$'
$groups = @{}
foreach ($line in $buildOutput) {
    $m = [regex]::Match($line, $errorPattern)
    if (-not $m.Success) { continue }

    $code = $m.Groups['code'].Value
    $msg = $m.Groups['msg'].Value
    $member = [regex]::Match($msg, "^'(?<t>[^']+)' does not contain a definition for '(?<m>[^']+)'")
    $namespaced = [regex]::Match($msg, "^The type or namespace name '(?<x>[^']+)' does not exist in the namespace '(?<ns>[^']+)'")
    $quoted = [regex]::Match($msg, "'(?<q>[^']+)'")
    if ($nameCodes -notcontains $code) { $name = $msg }
    elseif ($member.Success) { $name = "$($member.Groups['t'].Value).$($member.Groups['m'].Value)" }
    elseif ($namespaced.Success) { $name = "$($namespaced.Groups['ns'].Value).$($namespaced.Groups['x'].Value)" }
    elseif ($quoted.Success) { $name = $quoted.Groups['q'].Value }
    else { $name = $msg }

    $file = if ($m.Groups['file'].Success) { $m.Groups['file'].Value } else { '(場所なし)' }
    if ($file.StartsWith($SrcDir, [StringComparison]::OrdinalIgnoreCase)) { $file = $file.Substring($SrcDir.Length) }
    $file = $file.Replace('\', '/')

    $groupKey = "$code $name"
    if (-not $groups.ContainsKey($groupKey)) {
        $head = ($name -split '[.<]')[0]
        $isMte = $mteTypes.ContainsKey($head) -or ($member.Success -and $mteExtensions.ContainsKey($member.Groups['m'].Value))
        $groups[$groupKey] = [pscustomobject]@{ Code = $code; Name = $name; Count = 0; Files = @{}; Mte = $isMte }
    }
    $group = $groups[$groupKey]
    $group.Count++
    $group.Files[$file] = 1 + [int]$group.Files[$file]
}

$total = [int]($groups.Values | Measure-Object -Property Count -Sum).Sum
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('# dotnet build の C# のエラーを、見つからない名前ごとにまとめたもの。tools/port/build-errors.ps1 が書く')
$lines.Add("エラー: $total 件 (名前 $($groups.Count) 個)")
foreach ($section in @(@{ Title = 'MTEUtils のうちまだリンクしていない型とメンバー'; Mte = $true }, @{ Title = 'それ以外'; Mte = $false })) {
    $items = @($groups.Values | Where-Object { $_.Mte -eq $section.Mte } |
        Sort-Object -Property @{ Expression = 'Count'; Descending = $true }, @{ Expression = 'Name'; Descending = $false }, 'Code')
    $sum = [int]($items | Measure-Object -Property Count -Sum).Sum
    $lines.Add('')
    $lines.Add("## $($section.Title) ($sum 件、名前 $($items.Count) 個)")
    foreach ($item in $items) {
        $lines.Add(('{0,5}  {1}  {2}' -f $item.Count, $item.Code, $item.Name))
        foreach ($f in ($item.Files.Keys | Sort-Object)) {
            $lines.Add(('         {0}: {1}' -f $f, $item.Files[$f]))
        }
    }
}

$previous = @{}
if (& git -C $RepoDir ls-tree --name-only HEAD 'tools/port/build-errors.txt') {
    foreach ($l in (& git -C $RepoDir show 'HEAD:tools/port/build-errors.txt')) {
        $p = [regex]::Match($l, '^\s*(?<n>\d+)  (?<code>CS\d+)  (?<name>.+)$')
        if ($p.Success) { $previous["$($p.Groups['code'].Value) $($p.Groups['name'].Value)"] = [int]$p.Groups['n'].Value }
    }
}

[System.IO.File]::WriteAllLines($OutFile, $lines, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "エラー $total 件、名前 $($groups.Count) 個を $OutFile に書きました"

if ($previous.Count -gt 0) {
    $grown = @($groups.Values | Where-Object { -not $previous.ContainsKey("$($_.Code) $($_.Name)") -or $_.Count -gt $previous["$($_.Code) $($_.Name)"] })
    if ($grown.Count -gt 0) {
        Write-Host 'HEAD より増えた名前:'
        foreach ($g in $grown) {
            $before = if ($previous.ContainsKey("$($g.Code) $($g.Name)")) { $previous["$($g.Code) $($g.Name)"] } else { 0 }
            Write-Host ('  {0} {1}: {2} -> {3}' -f $g.Code, $g.Name, $before, $g.Count)
        }
        exit 1
    }
}

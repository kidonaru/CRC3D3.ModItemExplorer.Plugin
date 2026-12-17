<#
.SYNOPSIS
    リリース用スクリプトのリポジトリ固有の設定。common.ps1 が読み込む。
    tools\release\ の他のファイルは 4 リポジトリで同じ内容にし、違いはこのファイルだけに置く。
#>

# zip 名・配備フォルダ名・DLL 名に使う
$PluginName = 'CRC3D3.ModItemExplorer.Plugin'
# リポジトリ直下からの相対パス
$ProjectFile = 'CRC3D3.ModItemExplorer.Plugin.csproj'
# テストが無いリポジトリでは $null
$TestProject = 'tests\CRC3D3.ModItemExplorer.Plugin.Tests'
# バージョンを持つファイル。Pattern はバージョン文字列そのものだけに一致させる (前後は先読み・後読みで指定する)
$VersionFiles = @(
    @{ Path = 'CRC3D3.ModItemExplorer.Plugin.csproj'; Pattern = '(?<=<Version>)[\d.]+(?=</Version>)' }
)
# zip のルートに置く文書 (リポジトリ直下からの相対パス)
# MTEUtils の著作権表示と許諾文は THIRD-PARTY-NOTICES.md に全文を載せる (zip 単体で読めるように)
$RootFiles = @('README.md', 'THIRD-PARTY-NOTICES.md')
# zip に必ず入っているべきファイル (プラグインフォルダからの相対パス。DLL は常に確かめるので書かない)
$RequiredPaths = @('..\CRC3D3.ShaderServant\CRC3D3.ShaderServant.dll', '..\CRC3D3.ShaderServant\LICENSE.txt')
# Release Note から張るドキュメントサイトのページ
$DocsUrl = 'https://kidonaru.github.io/CRC3D3.Docs/plugins/mod-item-explorer'

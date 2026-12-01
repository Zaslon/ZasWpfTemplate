# 任意項目の組み合わせごとにテンプレートからアプリを生成し、ビルドとテストを通す。
# リポジトリ自身は全部入り（Directory.Build.props）でしかビルドされないので、
# #if (Memo) の外し忘れや #else 側の誤りは、ここで生成物を試さないと見つからない。
# テンプレートは一時フォルダのハイブに入れるので、利用者が入れている dotnet new の一覧には触れない。
param(
    [string]$OutDir = (Join-Path ([IO.Path]::GetTempPath()) "zaswpf-verify")
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$hive = Join-Path $OutDir 'hive'
if (Test-Path $OutDir) { Remove-Item -Recurse -Force $OutDir }
New-Item -ItemType Directory -Force $OutDir | Out-Null

dotnet new install $repo --debug:custom-hive $hive | Out-Null
if ($LASTEXITCODE -ne 0) { throw "テンプレートを入れられませんでした" }

$variants = @(
    @{ Name = 'Minimal'; Args = @() },
    @{ Name = 'WithMemo'; Args = @('--memo') }
)
$failed = @()
foreach ($v in $variants) {
    $dir = Join-Path $OutDir $v.Name
    Write-Host "== $($v.Name) =="
    dotnet new zaswpf -n $v.Name -o $dir @($v.Args) --debug:custom-hive $hive | Out-Null
    if ($LASTEXITCODE -ne 0) { $failed += "$($v.Name): 生成"; continue }

    # 生成物にテンプレートの記法やリポジトリ専用のファイルが残っていないか。
    $leftovers = Get-ChildItem -Recurse -File $dir -Include *.cs, *.xaml, *.resx, *.csproj, *.md |
        Select-String -Pattern '#if \(|#endif|#else'
    if ($leftovers) { $failed += "$($v.Name): 条件の記法が残っている: $($leftovers -join '; ')" }
    foreach ($repoOnly in 'Directory.Build.props', 'scripts', 'LICENSE') {
        if (Test-Path (Join-Path $dir $repoOnly)) { $failed += "$($v.Name): $repoOnly が生成物に入っている" }
    }

    dotnet test (Join-Path $dir "$($v.Name).sln") --nologo -v q
    if ($LASTEXITCODE -ne 0) { $failed += "$($v.Name): テスト" }
}

if ($failed) {
    $failed | ForEach-Object { Write-Host "NG $_" -ForegroundColor Red }
    exit 1
}
Write-Host "OK: $($variants.Name -join ', ')" -ForegroundColor Green

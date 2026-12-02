# ZasWpfTemplate

ZasDesignSystem の見た目と殻を備えた WPF アプリを作る `dotnet new` テンプレート。C# / .NET 8 / WPF 製。
OBS で画面を配信しながら使うことを前提に、確認ダイアログやメニューの一覧をすべて窓の中に描く。

## 作られるアプリ

- 上端はタイトル行とメニューバーの 2 段。メニューは ファイル・表示・ウィンドウ・設定・ヘルプ で、Alt か F10 で移る。メニューバーの右にはツールバーのボタンを置く。
- タイトル行の最大化ボタンに乗せると、Windows 11 のスナップレイアウトが出る。
- 下端はフッタのステータスバー。警告と失敗の知らせは一瞬光らせる。
- 画面はタブで並び、枠の四隅を引くと枠を割る・結合する。タブは並べ替え、別の枠や独立ウィンドウへ運べる。割り付けと窓の大きさは次の起動に引き継ぐ。
- 確認ダイアログは窓の中に描くので、OBS のウィンドウキャプチャに映る。
- 設定ウィンドウは「一般」（言語・配色・高コントラスト・窓の大きさ）と「表示」（UI 倍率・文字の大きさ・書体・密度）の 2 タブ。どの項目も選んだ時点で反映する。
- 配色はダークとライト。高コントラスト（白黒、地は白か黒）にもでき、Windows のハイコントラストがオンならその色に従う。UI 文字列は日本語と英語。
- 未保存の変更はヘッダに印を出し、閉じる・終了するときに確かめる。
- 拾いそこねた例外は `error.log` に残し、確認ダイアログで知らせてアプリを続ける。
- 見本の画面として「ホーム」（閉じられない据え置きの画面）を置いてある。`--memo` を付けると「メモ」（書くと未保存になる画面）も入る。

## テンプレートから作る

.NET 8 SDK が要る。

1. テンプレートを入れる。

   ```
   dotnet new install <このリポジトリのフォルダ>
   ```

2. アプリを作る。`-n` に渡した名前が、名前空間・アセンブリ名・`%APPDATA%` の下のフォルダ名・窓の題になる。C# の識別子として使える名前（ハイフンや空白を含まない名前）にする。

   ```
   dotnet new zaswpf -n MyApp
   ```

   次の任意項目は、付けたときだけ入る。付けなければ、そのコードは生成物に残らない。

   | 引数 | 入るもの |
   | --- | --- |
   | `--memo` | 見本の画面「メモ」と、それを開くツールバーのボタン。書きかけの確認（未保存の印・閉じるときの確認）の実例になる。 |

3. 作ったフォルダでビルドして起動する。

   ```
   cd MyApp
   dotnet test MyApp.sln
   dotnet run --project MyApp.csproj
   ```

テンプレートを外すときは `dotnet new uninstall <このリポジトリのフォルダ>` を実行する。

生成したアプリには、アプリ用の `README.md`（名前と設定の置き場だけを書いたひな形）と `docs/development.md` が入る。この README と `LICENSE` は入らない。画面の足し方は `docs/development.md` の「画面を足す」にある。

## テンプレートを直す

このリポジトリは、任意項目をすべて入れた形でビルドし、テストする（`Directory.Build.props` が `Memo` を定義する）。

- 任意項目のコードは、C# では `#if (Memo)`、XAML と resx では `<!--#if (Memo)-->` で囲む。`dotnet new` が引数で評価し、囲みの行ごと消す。
- 任意項目だけのファイルは、`.template.config/template.json` の `modifiers` で外す。
- 任意項目を足すときは、`template.json` の `symbols`、`.template.config/dotnetcli.host.json` の引数名、`Directory.Build.props` の定義、`scripts/verify-template.ps1` の組み合わせの 4 か所に足す。
- 生成したアプリの README は `.template.config/app/README.md` から作る。

### ビルドとテスト

.NET 8 SDK が要る。コマンドはリポジトリのフォルダで実行する。

1. 任意項目をすべて入れた形でビルドし、単体テストを通す。

   ```
   dotnet build ZasWpfTemplate.sln
   dotnet test ZasWpfTemplate.sln
   ```

2. 起動して画面を確かめる。設定は `%APPDATA%\ZasWpfTemplate\` に書かれる。

   ```
   dotnet run --project ZasWpfTemplate.csproj
   ```

3. テンプレートから生成したアプリを確かめる。

   ```
   powershell -File scripts\verify-template.ps1
   ```

   任意項目の組み合わせごとにアプリを生成し、条件の記法の消し残しを調べ、テストを通す。すべて通ると、最後に `OK: Minimal, WithMemo` と出る。
   テンプレートと生成したアプリは `%TEMP%\zaswpf-verify\` に置くので、入れてあるテンプレートには触れない。このフォルダは、実行するたびに消して作り直す。

手順 1 と 2 のビルドは、`version.patch.txt` のパッチ番号を進める。進めたくないときは、`dotnet build` と `dotnet test` に `-p:BumpVersion=false` を付ける。`dotnet run` には `--no-build` を付ける。番号の決まりは [開発者向けの「版」](docs/development.md#版) にある。

## 設定と記録

`%APPDATA%\ZasWpfTemplate\` に置く。

- `settings.json`: 言語・配色・高コントラスト・表示の設定・窓の大きさ・画面の割り付け。
- `error.log`: 拾いそこねた例外と、設定の読み書きの失敗。

## ドキュメント

- [開発者向け](docs/development.md): ビルドとテスト、画面の足し方、版、配布用の実行ファイル、OBS 前提の実装制約、テーマの制約。

## ライセンス

このテンプレートは [MIT License](LICENSE) です。

### 同梱物の表記

アイコン（`Themes/Icons.xaml`）は Google の [Material Symbols](https://fonts.google.com/icons)（Rounded）を基に、塗りを変更できるようにしたものです（Apache License 2.0、[licenses/LICENSE-material-symbols.txt](licenses/LICENSE-material-symbols.txt)）。変更箇所は各図形の直前のコメントに記してあります。

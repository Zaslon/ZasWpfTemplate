# ZasWpfTemplate

ZasDesignSystem の見た目と殻を備えた WPF アプリを作る `dotnet new` テンプレート。C# / .NET 8 / WPF 製。
OBS で画面を配信しながら使うことを前提に、確認ダイアログやメニューの一覧をすべて窓の中に描く。

## 作られるアプリ

- 上端はタイトル行とメニューバーの 2 段。メニューは ファイル・表示・ウィンドウ・設定・ヘルプ で、Alt か F10 で移る。メニューバーの右にはツールバーのボタンを置く。
- タイトル行の最大化ボタンに乗せると、Windows 11 のスナップレイアウトが出る。
- 下端はフッタのステータスバー。警告と失敗の知らせは一瞬光らせる。
- 画面はタブで並び、枠の四隅を引くと枠を割る・結合する。タブは並べ替え、別の枠や独立ウィンドウへ運べる。割り付けと窓の大きさは次の起動に引き継ぐ。
- 確認ダイアログは窓の中に描くので、OBS のウィンドウキャプチャに映る。
- 設定ウィンドウは「一般」（言語・配色・窓の大きさ）と「表示」（UI 倍率・文字の大きさ・書体・密度）の 2 タブ。
- 配色はダークとライト。UI 文字列は日本語と英語。
- 未保存の変更はヘッダに印を出し、閉じる・終了するときに確かめる。
- 拾いそこねた例外は `error.log` に残し、確認ダイアログで知らせてアプリを続ける。
- 見本の画面として「ホーム」（閉じられない据え置きの画面）と「メモ」（書くと未保存になる画面）を置いてある。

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

3. 作ったフォルダでビルドして起動する。

   ```
   cd MyApp
   dotnet test MyApp.sln
   dotnet run --project MyApp.csproj
   ```

テンプレートを外すときは `dotnet new uninstall <このリポジトリのフォルダ>` を実行する。

## 画面を足す

入力は View から Intent として根（`Root/AppRoot.cs`）へ上がり、`Mediator/AppMediator.cs` が裁定する。View は判断を持たず、ViewModel は描画パラメータの入れ物になる。
画面を 1 つ足すときは、次の箇所に手を入れる。例は `NotesViewModel` という画面を足す場合。

1. `ViewModels/OverlayViewModels.cs` に `OverlayViewModel` の派生クラス `NotesViewModel` を足し、コンストラクタで `Title` を設定する。
2. `Mediator/ScreenRegistry.cs` の表に `new("NotesViewModel", PrefersFloating, IsPinned)` の行を足す。
   - `PrefersFloating` が真なら、行き先を覚えていないときに独立ウィンドウで開く。
   - `IsPinned` が真なら、タブを閉じられない。
   - 表に無い画面は既定の規則で黙って動く。登録漏れは `Tests/MediatorRulesTests.cs` の `Registry_CoversExactlyAllScreens` が見つける。
3. `Views/NotesPanel.xaml` に `UserControl` を作り、`App.xaml` に `NotesViewModel` と `NotesPanel` を結ぶ `DataTemplate` を足す。
4. 開く入口を足す。
   - `Mediator/Contracts.cs` の `AppCommand` に `ShowNotes` を足す。
   - `Mediator/CommandGate.cs` に `ShowNotes` の可否を足す。
   - `AppMediator.OpenScreen` に `case AppCommand.ShowNotes: ShowTool(() => new NotesViewModel());` を足す。開いていればそのタブを前に出す。
   - `AppMediator.BuildViewMenu` に `Screen(...)` の行を足す。ツールバーにも置くなら、`Views/MainWindow.xaml` に `r:IntentTrigger.OnClick="OpenScreenRequested"` のボタンを足す。
5. UI 文字列を足す。`Resources/Strings.cs` のプロパティと、`Strings.resx`・`Strings.en.resx`・`Strings.template.resx` の 3 つにキーを足す。
6. 画面から裁定を求める操作があれば、`Root/UiIntent.cs` の `IntentKind` に種類を足す。View からは `RaiseIntent` か `r:IntentTrigger.OnClick` で上げ、`AppMediator.Route` で受ける。
7. 書きかけを持つ画面なら、`AppMediator.UnsavedMessageOf` に確認文を返す行を足し、`AppMediator.Doc` がその画面の状態を返すようにする。
8. 初回起動の割り付けに置くなら、`ViewModels/DockLayout.cs` の `Fresh` と `AppMediator.Start` に足す。

見本の画面が要らなくなったら、`MemoViewModel`・`Views/MemoPanel.xaml`・`Tests/MemoTests.cs` と、上の各箇所にある `Memo` の行を消す。

## 設定と記録

`%APPDATA%\ZasWpfTemplate\` に置く。

- `settings.json`: 言語・配色・表示の設定・窓の大きさ・画面の割り付け。
- `error.log`: 拾いそこねた例外と、設定の読み書きの失敗。

## ドキュメント

- [開発者向け](docs/development.md): ビルドとテスト、版、配布用の実行ファイル、OBS 前提の実装制約、テーマの制約。

## ライセンス

このテンプレートは [MIT License](LICENSE) です。

### 同梱物の表記

アイコン（`Themes/Icons.xaml`）は Google の [Material Symbols](https://fonts.google.com/icons)（Rounded）を基に、塗りを変更できるようにしたものです（Apache License 2.0、[licenses/LICENSE-material-symbols.txt](licenses/LICENSE-material-symbols.txt)）。変更箇所は各図形の直前のコメントに記してあります。

# 開発者向け

## ビルドとテスト

.NET 8 SDK が要る。Visual Studio 2022 なら `ZasWpfTemplate.sln` を開いて実行できる。

```
dotnet build ZasWpfTemplate.sln -c Release
dotnet run --project ZasWpfTemplate.csproj
dotnet test ZasWpfTemplate.sln
```

単体テスト（`Tests/`、xUnit）は、画面の裁定（`Mediator/`）・入力の経路（`Root/`）・`Services/`・`ViewModels/`・`Presenters/` を窓を作らずに検査する。

- WPF の要素が要るテストは STA スレッドで走らせる（`Tests/Sta.cs`）。
- `App.xaml` のリソースが要るテスト（画面の組み立て）は、App を持つ専用のスレッドで走らせる（`Tests/AppThread.cs`）。
  このスレッドで開く `FramelessWindow` の窓は、Windows 上は表示中のまま画面に描かれず、最前面にもならない（`Tests/HiddenWindow.cs`）。画面を写し取って画素を調べるテストには使えない。
- 本物の起動処理（`App.OnStartup`）は `Tests/AppStartupTests.cs` だけが走らせる。
- 殻の振る舞いは、見本の画面ではなくテスト用の画面（`Tests/TestScreens.cs` の `ProbeA` など）で確かめる。見本の画面を消しても、これらのテストは残る。
- 利用者の `%APPDATA%\ZasWpfTemplate`（`settings.json`・`error.log`）には触れない。テストは起動時に置き場（`Services/AppDataDir.cs`）を一時フォルダへ向け直す。
  **`%APPDATA%` の下に新しいファイルを置くときは、必ず `AppDataDir` を通してパスを作ること**。直に組むと、テストが利用者の実データを読み書きする。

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

見本のメモ（`dotnet new` で `--memo` を付けたときだけ入る）が要らなくなったら、`MemoViewModel`・`Views/MemoPanel.xaml`・`Tests/MemoTests.cs` と、上の各箇所にある `Memo` の行を消す。`AppMediator.Doc` は `DocPhase.NoDocument` を返すようにし、`DockLayout.Fresh` はホームだけの 1 枠にする。

## 版

`ZasWpfTemplate.csproj` の `VersionMajor`・`VersionMinor` と、`version.patch.txt` のパッチ番号で版を組む。
`version.patch.txt` の中身は「次のビルドが名乗る番号」で、人手のビルドのたびに 1 つ進む。

- 環境変数 `CLAUDECODE`・`AI_AGENT`・`CI` のどれかがあるシェルでのビルドでは進めない。
- 明示して決めるときは `-p:BumpVersion=true` か `-p:BumpVersion=false` を渡す。
- `dotnet test` でビルドした成果物をそのまま配るときは、publish に `--no-build` を付ける。付けないと番号がもう 1 つ進む。

## 配布用の実行ファイル

```
dotnet publish ZasWpfTemplate.csproj -c Release
dotnet publish ZasWpfTemplate.csproj -c Release -p:SelfContained=true   # ランタイムの無い環境向け
```

- 出力は `bin\Release\net8.0-windows\win-x64\publish\ZasWpfTemplate.exe` の 1 個（`win-x64` 固定）。
- 既定のビルドは約 0.6MB で、.NET 8 デスクトップランタイムが要る。
- 自己完結ビルドはランタイムを抱えて大きくなり、初回起動時に `%TEMP%\.net\ZasWpfTemplate\` へネイティブ DLL を展開する。exe を消しても展開先は残る。
- pdb は exe に埋め込んである。`error.log` のスタックトレースに行番号が出る。

## ビルド成果物の削除

```
dotnet msbuild ZasWpfTemplate.csproj -t:Distclean
```

`bin\`・`obj\`・展開先 `%TEMP%\.net\ZasWpfTemplate\` をまとめて消す。`dotnet clean` は `publish\` を残すので、古い exe を残したくないときはこちらを使う。

- **publish した exe も消える**。配る exe は先に別の場所へコピーするか、`-o` で `bin\` の外へ出しておく。
- アプリを起動したままだと exe がロックされて消しきれない。

## OBS 前提の実装制約

OBS の［ウィンドウキャプチャ］は対象ウィンドウの HWND だけを取り込む。別ウィンドウとして生成される UI 要素は配信に映らないので、次の構成を取っている。

- `MessageBox`・`ContextMenu`・`ComboBox` のドロップダウンは使わない。確認と警告は、本体の窓の中にある確認ダイアログの層（`MainViewModel.ModalOverlay`）に描く。
- `ToolTip` も配信に映らないので、補助の説明にだけ使う。それが唯一の手掛かりになる情報は、画面上の文字や図形でも示す。
  未保存はヘッダの点と「未保存」の文字で示す。タイトルの `*` はタスクバーと Alt+Tab 用で、枠を消したウィンドウの中には描かれない。
- 標準の枠は消してある（`WindowStyle="None"` と `WindowChrome`）。移動・最大化・最小化・閉じるは自前で持つ。ウィンドウの大きさは `settings.json` に覚える。
- 自前の最大化ボタンに乗せると、Windows 11 のスナップレイアウトが出る（`Views/SnapLayout.cs`）。Windows は `WM_NCHITTEST` に `HTMAXBUTTON` と答えた場所を最大化ボタンとみなして一覧を出すので、窓の手続きに割り込み、ボタンの上ではそう答える。
  - `HTMAXBUTTON` と答えた場所は非クライアント領域になり、WPF にマウスの入力が届かない。マウスでは `Click`・`IsMouseOver`・`IsPressed` が動かず、ToolTip も出ない（代わりに一覧が出る）。
  - そのためホバーと押下は、非クライアントのメッセージ（`WM_NCMOUSEMOVE`・`WM_NCMOUSELEAVE`・`WM_NCLBUTTONDOWN`・`WM_NCLBUTTONUP`）から `SnapLayout.ButtonState` に起こす。`Themes/Theme.xaml` の `MaximizeIconButton` のトリガーがそれを読み、`IconButton` のホバー・押下と同じ見た目にする。離したときはボタンの `Click` を上げるので、最大化はクリックと同じ処理を通る。
  - キーボードと UI オートメーションは、`Button` の `Click` をそのまま通る。
  - 割り込みは `OnSourceInitialized` で `base` の後に足す。`WindowChrome` も `WM_NCHITTEST` に答え、後から足した手続きほど先に呼ばれるため。
  - 確認ダイアログの層に覆われたボタンには `HTMAXBUTTON` と答えない。
  - `WindowStyle` は `None` のままにする。`None` と `WindowChrome` の組み合わせでも、`HTMAXBUTTON` と答えれば一覧が出る。
  - 最大化ボタンを持つ窓を足すときは、ボタンの `Style` を `MaximizeIconButton` にし、`OnSourceInitialized` で `SnapLayout.Attach` を呼ぶ。
- 最大化した窓は、`Views/MaximizedBounds.cs` がモニタの作業領域に合わせる。標準の枠が無い窓を、Windows はモニタ全体より枠の太さだけ大きく最大化し、中身の端が欠けるため。
  - `ResizeMode` が `CanResize` の窓を足すときは、最大化ボタンが無くても `OnSourceInitialized` で `MaximizedBounds.Attach` を呼ぶ。Win+↑ や画面の上端へのドラッグで最大化できるため。
  - 最大化中は `WM_NCHITTEST` に `HTCLIENT` と答え、窓の縁の大きさを変える帯を働かせない。画面の上端でもヘッダを掴めるようにするため。`SnapLayout.Attach` は `MaximizedBounds.Attach` の後に呼ぶ。逆にすると最大化中にスナップレイアウトが出ない。
- ヘッダのダブルクリックは最大化と元に戻すを切り替え、最大化中のドラッグは窓を元の大きさに戻して動かす（`Views/HostWindow.cs`）。最大化ボタンの無い設定ウィンドウでは、ドラッグだけが働く。
- 窓の外周の線（1px）は `Themes/Theme.xaml` の `FramelessWindow` が引き、最大化中は消す。標準の枠を消した窓を足すときは、この `Style` を付ける。
- 最小化・最大化・閉じるのボタン（`Themes/Theme.xaml` の `CaptionButton` と、その派生の `MaximizeIconButton`・`CloseIconButton`）は、ヘッダの上端・下端・右端まで押せる。
  - ヘッダの上下と右には `Padding` を付けず、余白は題の側に付ける。
  - 窓の縁の大きさを変える帯（`WindowChrome` の `ResizeBorderThickness`）と重なる所は、ボタンを優先する。ボタンのある右上の隅では、窓の大きさを変えられるのは外周の線（1px）の上だけになる。
- 持ち出したタブの独立ウィンドウ（`Views/FloatingWindow.xaml`）と設定ウィンドウは、意図的に別 HWND にしてある。
- OS のダイアログ（ファイルの選択など）を足すと、その窓は配信に映らない。

窓の中に一覧を描くため、次のコントロールを自前で持つ。

- `Views/DropDown.cs`: プルダウン。一覧を `Popup` ではなく、ウィンドウ最上段の `AdornerDecorator` に描く。`IsEditable` で一覧に無い値も打てる。
- `Views/MenuButton.cs`: メニューバーの見出し。一覧は DropDown と同じく `AdornerDecorator` に描く。
  項目は `MenuActionSpec`（見出し・アクセスキー・ショートカットの表示と、上げる Intent だけの入れ物）で、並びと有効・無効は `Mediator/AppMediator.cs` が組む。
  メニューバーのキー操作（Alt・F10・Alt+文字・左右の矢印・Esc で元の要素へ戻る）は `MenuButton` と `Views/MainWindow.xaml.cs` が持つ。
  項目の右端のショートカットは表示だけで、キーの割り当ては `MainWindow.OnShortcutKeyDown` が持つ。
- `Views/SelectableText.cs`: 選んでコピーできる本文。読み取り専用の `TextBox` を素の文字に見えるまで削ったもの（`TextBlock` は文字を選べないため）。
  標準の右クリックメニューは `Popup` なので出さない。ホイールは中の `ScrollViewer` が食うので、親へ流し直す。
- `Views/RadioGroup.cs`・`Views/HeadedRow.cs`: ラジオグループ（ZasDesignSystem components.md「ラジオグループ」）。配色と密度に使う。
  Tab では選択中の選択肢にだけ止まり、矢印キーでフォーカスと選択を同時に移す。
- `Views/EditorContextMenuStyler.cs`: 入力欄の右クリックで WPF が開く標準メニューに、`Theme.xaml` の見た目を当てる。

設定ウィンドウの項目は、どのタブも選んだ時点で反映する（ZasDesignSystem rules.md「設定は選んだ時点で反映する」）。［適用］・［キャンセル］は置かず、閉じるときに確かめもしない。

- 配色と高コントラストはラジオボタンの Intent で、言語と窓の大きさは `SettingsViewModel.Changed` で `AppMediator` に届き、その場で `settings.json` に書く。表示の設定（`ViewModels/DisplaySettingsViewModel.cs`）は「表示」タブに置き、`DisplaySettingsViewModel.Changed` で届く。
- 窓の大きさの入力欄は、フォーカスが外れたときか Enter で確定する。下限より小さい値は `AppMediator` が直して入力欄へ書き戻す。
- 言語は保存だけして、画面は再起動まで変わらない（`x:Static` の文字列が窓を作るときに一度だけ読まれるため）。設定画面にその旨を書いてある。
- 項目を足すときも同じく選んだ時点で反映する。［適用］を要る項目を混ぜない（rules.md「設定の反映方式を混在させない」）。

## テーマの制約

配色は `Themes/Dark.xaml`・`Themes/Light.xaml`・`Themes/HighContrast.xaml`、コントロールの外見は `Themes/Theme.xaml` に置く。キー名を変えると確認ダイアログの層まで壊れるので、調整は値の変更でおこなう。

- 起動時に `Views/ThemePalette.cs` が配色の辞書を選び、そのあとアイコンの辞書（`Themes/Icons.xaml`）、外見の辞書の順に読み込む。選び方は `ThemePalette.Select` のとおり。
  - Windows のハイコントラストがオンなら、それに従う。OS の色（`SystemColors`）で配色を組み立て、アプリの配色と高コントラストの設定は使わない（設定画面の選択肢も無効にする）。
  - そうでなく、設定の高コントラストがオンなら、白黒の配色にする。地の色は設定の配色で決まり、ライトなら白、ダークなら黒にする。
  - どちらでもなければ、設定の配色（OS に合わせる・ライト・ダーク）に従う。
- 設定で配色か高コントラストを選ぶと、`AppMediator` が `HostCommand.ApplyTheme` を出し、`App` が `ThemePalette.Load` で配色の辞書を入れ替える。再起動は要らない。値が変わらないときは入れ替えない。
- Windows のハイコントラストの切り替えと、その色やアプリ モードの変更は、`ThemePalette` が OS の通知を受けて読み直す。
- **配色の辞書にあるキー（色・ブラシ）は `DynamicResource` で、それ以外（スタイル・アイコン・変換器・画面の中のキー）は `StaticResource` で引く**。`Theme.xaml` の中も画面の XAML もコードも同じ。
  - この約束のおかげで、配色を選び直すときは `ThemePalette.Load` を呼び直すだけで済む。配色の辞書だけを同じ位置で入れ替え、外見は読み直さない。
  - 配色を `StaticResource` で引くと、引いた時点の色で固まり、切り替えが届かない。
  - 配色に依存しないものを `DynamicResource` で引くと、キーの打ち間違いが黙って無視され、`Storyboard` の中では例外になる。
  - コードでは、配色は `SetResourceReference`、それ以外は `FindResource` で引く。
  - `Tests/ThemePaletteTests.cs` が XAML の参照を検査する。
- 配色の辞書は `App.xaml` に書かない。`ThemePalette` が入れ替える位置を持てなくなる。
- `Theme.xaml` の中に色の値を書かない。配色の辞書に置かないと切り替えの対象から漏れる。`Tests/ThemePaletteTests.cs` が検査する。
- `Storyboard` の中では `DynamicResource` を使えない（固定されるため）。アニメーションで色を動かす場合は、配色を引いた部品の `Opacity` などを動かす。
- `App.xaml` の `DataTemplate` からは `Theme.xaml` のキーを `StaticResource` で引けない。`App.xaml` を読む時点ではまだ登録されておらず、起動直後に `XamlParseException` で落ちる。画面の中身は画面ごとの `UserControl` に置く。
- `Dark.xaml`・`Light.xaml`・`HighContrast.xaml` は同じキーを持つ。どれかにしか無いキーは、その配色のときだけ見つからずに落ちる。
- 高コントラスト（ZasDesignSystem tokens.md「高コントラストモード」）は地と図の 2 色だけで描き、選択中や押下は図と地の反転で示す。ライト・ダークでは気付かない取り違えが、高コントラストでだけ文字が消える形で出る。
  - ファイルで持つのは地が白の組（`HighContrast.xaml`）だけで、地が黒の組と OS の色の組は `ThemePalette` がその色を値で置き換えて作る。そのため `HighContrast.xaml` には白・黒・`#767676`（無効）・透明以外の色を書かない。`Tests/ThemePaletteTests.cs` が検査する。
  - 影・半透明・背面を覆う色は使わない。`Scrim` と運び先・結合の塗り（`DropFill`・`JoinFill`）は透明にし、運び先は破線（`DropBorder`）、結合は実線（`JoinBorder`）の枠で示す。
  - ホバーの面（`RowHover`・`ButtonHover`）は地と同じ色になるので、ホバーは `Views/HoverRing.cs` が部品の内側に重ねる太さ 2 の枠で示す。ホバーで見た目が変わる部品のスタイルには `v:HoverRing.IsOn` を立てる。部品の `BorderThickness` を太くすると中身が動くため、枠は AdornerLayer に描く。
  - ステータスバーは光らせない。失敗の通知を表示している間だけ、図と地を反転する（`Views/MainWindow.xaml`）。
  - 配色の値だけでは表せない切り替えは、`Views/ContrastState.cs` の `IsHigh`・`FollowsSystem` を `{x:Static}` でバインドして行う。
  - 押下で背景を塗るボタンの文字（`ButtonTextActive`）は地の色になる。背景を塗らないボタン（`GhostButton` とそれを継ぐもの）の押下には `GhostTextActive` を使う。
  - 選択中の面（`AccentDim`）は図の色になる。その上の文字は `SelectedText` にする。
  - 選択していないタブの枠は `TabBorder` で引く。ライト・ダークでは透明で、高コントラストではタブ列とページが同じ地になるため図の色になる。
  - タブの間隔を `TabItem` の右の正の `Margin` で取らない。`TabPanel` はその分だけタブの右端を削り、右の枠が消える。間隔はテンプレートの中の要素の `Margin` で取る。
- 既定の TextBlock スタイルは文字色を本文色に固定する。`App` のリソースにある暗黙のスタイルなので、`ContentPresenter` が文字列から作る TextBlock にも掛かる。
  - 塗りや状態で文字色を変える部品のテンプレートでは、`ContentPresenter.Resources` に `<Style TargetType="TextBlock" BasedOn="{StaticResource InheritText}" />` を置き、部品の `Foreground` を継がせる。
  - 置き場所は `ContentPresenter.Resources` に限る。`ContentPresenter` が作る TextBlock は、暗黙のスタイルを探すときにテンプレートの中の祖先（枠の `Border` など）を見ず、`ContentPresenter` の次はアプリのリソースへ飛ぶ。祖先の Resources に置いても効かない。
  - ダークでは本文色と塗りの上の文字色（`OnFill`）がどちらも白に近く、継ぎ漏れに目で気付けない。`Tests/ThemePaletteTests.cs` の `LabeledControls_TextInheritsColorFromTheTemplate` が、文字を載せる部品（ボタン・チェックボックス・一覧の行・タブ・メニューの項目・ToolTip）のスタイルをすべてたどり、文字色の出どころが継承であることを確かめる。スタイルを足せば自動で対象に入る。
  - コードで作る TextBlock は、空のスタイルを明示して同じことをする（`Views/LocalizedText.cs` の `BuildTextBlock`）。
- 影とぼかし（`DropShadowEffect` などの `Effect`）は使わない。ビットマップ化されて文字がにじみ、キャプチャの画質が落ちる。奥行きは面の明暗と枠線で表す。
- 一覧の行やメニューの項目のホバーは、置いた面の一段上の階調（`RowHover`）で塗る。`Panel` で塗る器（`PanelSurface`・`Card` など）はスタイルで `v:PanelHover.IsOn` を立て、中の部品が引く `RowHover` を `RowHoverOnPanelColor` に差し替える。中の部品は `RowHover` を `DynamicResource` で引く。
  - 差し替えを `Style.Resources` にブラシで置いてはいけない。同じスタイルの器すべてでブラシ 1 つを共有し、配色を切り替えても色が追随しない。`Views/PanelHover.cs` は器ごとにブラシを作る。
  - `Tests/ThemePaletteTests.cs` が、切り替えの後も届くことを検査する。
- ボタンのホバーと押下で文字に下線を引かない。Windows の標準のボタンには付かず、リンクと紛れる。
- 上端はタイトル行（アプリの顔・アプリ名・未保存の印・最小化・最大化・閉じる）とメニューバー（メニューと近道のボタン）の 2 段。
  最大化と元に戻すのボタンは、窓の状態に合わせてコードビハインドが `Content` のアイコン（`Icon_crop_square`・`Icon_filter_none`）を差し替える。
- `TabItem` のカスタムテンプレートでは、ヘッダー用の `ContentPresenter` に必ず `ContentSource="Header"` を付ける。
  省略するとページ本体がヘッダー枠に描かれ、内側の ScrollViewer がスクロールできなくなる。中に FlowDocument があると、無限幅で Arrange されて PtsHost が FailFast（try/catch できない）でプロセスを落とす。
- 確認ダイアログの層と設定のページの ScrollViewer は `HorizontalScrollBarVisibility="Disabled"` にそろえる。横のはみ出しは折り返しと末尾の省略で吸収する。
- 暗黙の TextBlock スタイルは、明示した `Style` で打ち消される。`Label`・`SectionHeading` などのキー付きスタイルの側で `TextWrapping="Wrap"` を宣言し直さないと、長い案内文の末尾が切れる。
- 逆に `TextTrimming="CharacterEllipsis"` は `TextWrapping="NoWrap"` とセットで書く。既定が `Wrap` なので、書かないと省略記号が出ない。1 行に収めたい欄（フッタのステータス、案内文字）は両方を明示する。
- 入力欄の案内文字は `v:Placeholder.Text` 添付プロパティで付ける。TextBox のテンプレートが、空のときだけ表示する。

### 角の丸み

- 角の丸みは ZasDesignSystem tokens.md「角の丸み」の値だけを使う。
  - `12`（radius-card）: カード・ダイアログ・ポップアップ・タブのページ。
  - `8`（radius-control）: ボタン・入力欄・タブ・メニューの項目・一覧の行。
  - `6`（radius-chip）: タグ。
- 枠の内側に収める角は、外の値から枠の太さを引く（ラジオグループの両端の選択肢の `7`）。
- チェックボックスの箱は部品の面ではないので、DADS の比率（一辺 18 に `2`）のまま。
- 長丸は使わない。短いタグがほぼ真円になり、隣の部品と形がそろわない。そのため幅や高さが数 px の帯（一覧の選択の印・タブの下線・スクロールバーのつまみ）は角を丸めない。
- 角を丸める要素は `Border` ではなく `v:SquircleBorder`（`Views/SquircleBorder.cs`）で描く。`Border` の `CornerRadius` は円弧で、tokens.md は超楕円を求める。
  プロパティは `Border` と同じ名前で、Setter・Trigger・TemplateBinding はそのまま使える。子は輪郭で切り抜かない。
- キー付きの面のスタイル（`Card`・`DropDownPanel`・`DockTab`・`AreaCorner`・`RadioGroupFrame`）は `TargetType` が `v:SquircleBorder` なので、付ける要素も `v:SquircleBorder` にする。

### アイコン

- アイコンは `Themes/Icons.xaml`（ZasDesignSystem の `design-system/icons/wpf/Icons.xaml` の写し。Material Symbols Rounded）の `Icon_名前` を使う。手で編集せず、DS 側で生成し直したものを写す。
- ボタンの `Content` に `{StaticResource Icon_名前}` を渡すと、`Theme.xaml` の `Geometry` 用 DataTemplate が size-icon（24）でボタンの文字色に塗る。
- 文字に添えるときは `Viewbox` で 16 にする。`Path` の `Stretch` は使わない。図形の外接枠に合わせて拡大し、アイコンごとに大きさと位置が変わる。
- アプリアイコン（`ZasWpfTemplate.ico`）は `python AppIcon/build.py` で書き出す（要 Pillow）。図形と色は `build.py` が正で、原画 `AppIcon/app-icon.svg` も同じスクリプトが書き出す。ico を手で差し替えない。
  描き方と寸法は ZasDesignSystem `design-system/app-icons/README.md` に従い、32px 以下は隙間を広げた版で描く。窓の `Icon` は指定せず、実行ファイルのアイコンをそのまま使う。

### 文字・書体・倍率

- 文字の大きさは `{Binding Source={x:Static vm:FontScaleState.Instance}, Path=Scale, Converter={StaticResource ScaleFont}, ConverterParameter=body}` のように、ConverterParameter に文字スタイルのトークン名（`display`・`h1`・`h2`・`h3`・`body`・`dense`・`oneline`・`mono`・`small`）を書く。
- 大きさと行高は `Services/DisplayScale.cs` の `TextStyles` が持つ。文字の大きさは密度によらない。
- ConverterParameter に数値を書くと、その px に文字の大きさの倍率だけを掛ける。入力欄の幅やアイコンなど、文字に合わせて伸ばす寸法に使う。14px 未満の文字は作らない。

### 密度

- 「詰める」は、文字の大きさを変えずに余白と行の間を詰める。
  - 文字まで小さくすると、文字の大きさの設定と見分けが付かなくなる。
  - 行高は `TextStyles` の詰めるときの比に替わる。
  - 余白（Padding・Margin）は半分になる（`Services/DisplayScale.cs` の `Spacing`）。
- 余白は数値で直に書かず、`Padding="{v:Space '18,12'}"`・`<Setter Property="Margin" Value="{v:Space 24}" />` のように `{v:Space}` で書く。書き方は Thickness と同じ（1 値・2 値・4 値）で、値は標準の密度のもの。`,` を含むときは引用符で囲む。
  - 密度を切り替えると、開いている画面にもその場で届く。
  - 文字の倍率に合わせて伸ばす余白は `ScaleThickness` で書く。こちらも密度で詰めてから倍率を掛ける。
- 次のものは詰めず、数値のまま書く。
  - 4 未満の値。枠線を重ねる、下線の分だけずらすといった継ぎ目の調整で、詰めると線がずれる（`Spacing` も詰めない）。
  - 負の Margin と、それと対になる Padding。フォーカスの枠を外へ出す、光らせる範囲を広げるといった位置合わせで、対の値とずれる。
  - `MinHeight`・`MinWidth`。操作の範囲を狭めると押し違いが増える（ZasDesignSystem tokens.md の `size-control-*`・`size-target-*`）。
- UI 倍率は各ウィンドウの中身の根に `LayoutTransform` で掛ける（`FontScaleState.UiScaleTransform`）。別の視覚ツリーになる `ToolTip` とドラッグ中の影の窓には、それぞれ同じ倍率を掛けている。新しく別の窓や Popup を足すときも掛けること。窓の `MinWidth`・`MinHeight` にも倍率を掛ける（`ScaleMinSize`）。
- UI の書体は `FontScaleState.UiFont`（選んだ書体の後ろに、表示言語の既定の書体を並べたもの）。窓の `FontFamily` と、窓の外へ描くもの（ToolTip・案内文字・ドラッグ中の影）はこれを引く。`Strings.UIFont` を直に書かない。
- 入力欄とプルダウンの値は利用者のデータなので、`Strings.ContentFont`（既定言語の `Meta_UIFontFamily`）で描く。表示言語の書体は継がせない。
- フォーカス表示は `FocusVisualStyle`（`FocusRing`。color-accent・太さ 2・要素から 2 離す）で付け、キーボードで移ったときだけ描く。
  テンプレートの `IsFocused`・`IsKeyboardFocused` のトリガーでフォーカスを描かない（クリックでも出てしまう）。
  例外は入力欄（`TextBox` と打ち込める `DropDown`）で、クリックでも枠を color-accent・太さ 2 にする。枠を太くすると中の文字がずれるので、同じ角丸の枠を上に重ねて描く。

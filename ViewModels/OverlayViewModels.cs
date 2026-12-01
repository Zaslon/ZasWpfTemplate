using System.Collections.ObjectModel;
using System.Text.Json;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Resources;
using ZasWpfTemplate.Services;

namespace ZasWpfTemplate.ViewModels;

/// <summary>確認ダイアログの選択肢 1 つ。押されたら <see cref="Index"/> を ConfirmChoiceSelected で返す。</summary>
public sealed record ChoiceItem(string Label, bool IsDanger, int Index);

/// <summary>確認ダイアログ用の汎用オーバーレイ。中央固定のカードで、答えるまで先へ進めない問いに使う。</summary>
public sealed class ChoiceViewModel : OverlayViewModel
{
    public ChoiceViewModel(ConfirmSpec spec)
    {
        Title = spec.Title;
        Message = spec.Message;
        Choices = new ObservableCollection<ChoiceItem>(spec.Choices.Select((c, i) => new ChoiceItem(c.Label, c.IsDanger, i)));
    }

    public string Message { get; }

    public ObservableCollection<ChoiceItem> Choices { get; }
}

/// <summary>据え置きのホーム画面。閉じられないので、割り付けのどこかに必ず 1 枚ある。</summary>
public sealed class HomeViewModel : OverlayViewModel
{
    public HomeViewModel() => Title = Strings.Home_Title;
}

#if (Memo)
/// <summary>
/// 見本のメモ。ファイルには書き出さず、書いた内容があれば未保存として扱う
/// （閉じる・終了するときに確認が出る）。
/// </summary>
public sealed class MemoViewModel : OverlayViewModel
{
    private string _text = "";

    public MemoViewModel() => Title = Strings.Memo_Title;

    /// <summary>入力欄が TwoWay で書き込む。書いたことは MemoEdited で AppMediator に伝わる。</summary>
    public string Text
    {
        get => _text;
        set => Set(ref _text, value);
    }

    public bool HasChanges => Text.Length > 0;
}
#endif

/// <summary>
/// 設定ウィンドウ（SettingsWindow）の入力欄の入れ物。タブ束にもオーバーレイ層にも入らない。
/// 開いた時点の設定値を写し取っておき、［適用］で AppMediator がまとめて書き戻す。
/// </summary>
public sealed class SettingsViewModel : OverlayViewModel
{
    public SettingsViewModel(AppSettings settings)
    {
        Title = Strings.Settings_Title;
        Display = new DisplaySettingsViewModel(settings);

        Language = settings.Language;
        _theme = settings.Theme;
        _highContrast = settings.HighContrast;
        WindowWidth = settings.WindowWidth;
        WindowHeight = settings.WindowHeight;

        _initialSnapshot = Snapshot();
    }

    /// <summary>「表示」タブの中身。選んだ時点で反映するので、<see cref="HasChanges"/> にも［適用］にも含めない
    /// （ZasDesignSystem rules.md「設定の反映方式を混在させない」はタブ単位でそろえている）。</summary>
    public DisplaySettingsViewModel Display { get; }

    private bool _isDisplayTabSelected;

    /// <summary>メニューの「表示 → 表示の設定…」から開いたときは、このタブを前に出す。</summary>
    public bool IsDisplayTabSelected
    {
        get => _isDisplayTabSelected;
        set => Set(ref _isDisplayTabSelected, value);
    }

    /// <summary>開いた時点の入力欄の内容。<see cref="HasChanges"/> の基準にする。</summary>
    private readonly string _initialSnapshot;

    /// <summary>開いた時点から入力欄を変えたか。［適用］せずに閉じるときの確認に使う。</summary>
    public bool HasChanges => Snapshot() != _initialSnapshot;

    private string Snapshot() => JsonSerializer.Serialize(new object?[]
    {
        Language, Theme, HighContrast, WindowWidth, WindowHeight,
    });

    private ChoiceViewModel? _confirm;

    /// <summary>この窓の中に出す確認。設定ウィンドウはモーダルで本体を触れないので、本体の確認の層は使えない。</summary>
    public ChoiceViewModel? Confirm { get => _confirm; internal set => Set(ref _confirm, value); }

    private string _language = Languages.Default;

    /// <summary>表示言語コード（Languages.All のいずれか）。x:Static で参照する UI 文字列は
    /// 再起動しないと切り替わらない（Strings.cs 参照）ため、ここで選んでもすぐには反映しない。
    /// プルダウンの選択表示が追随するよう、素の自動プロパティにしない。</summary>
    public string Language
    {
        get => _language;
        set { if (Set(ref _language, value)) Raise(nameof(SelectedLanguage)); }
    }

    /// <summary>設定画面の言語プルダウンの選択肢。対応言語を増やすには Languages.All を編集する。</summary>
    public IReadOnlyList<LanguageOption> AvailableLanguages => Languages.All;

    /// <summary>言語プルダウン（v:DropDown）の選択中の項目。DropDown は SelectedValuePath を持たないので、
    /// 項目と言語コードをここで読み替える。</summary>
    public LanguageOption? SelectedLanguage
    {
        get => AvailableLanguages.FirstOrDefault(l => l.Code == Language);
        set { if (value is not null) Language = value.Code; }
    }

    private AppTheme _theme;
    /// <summary>配色。チップの選択表示が追随するよう PropertyChanged を出す（反映は［適用］のとき）。</summary>
    public AppTheme Theme { get => _theme; internal set => Set(ref _theme, value); }

    private bool _highContrast;
    /// <summary>高コントラストモード。地の色（白・黒）は <see cref="Theme"/> のライト・ダークで決まる。反映は［適用］のとき。</summary>
    public bool HighContrast { get => _highContrast; internal set => Set(ref _highContrast, value); }

    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }
}

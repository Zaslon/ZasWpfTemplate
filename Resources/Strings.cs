using System.Resources;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace ZasWpfTemplate.Resources;

/// <summary>
/// UI 文字列。既定（Strings.resx）は日本語、Strings.&lt;コード&gt;.resx が各対応言語を持つ。
/// プロパティ名は resx のキー名とそのまま一致させること。
///
/// ICU に無い言語コードも足せるよう、言語の照会に .NET 標準の CultureInfo /
/// サテライトアセンブリ機構は使っていない（csproj の WithCulture=false を参照）。
///
/// XAML からは x:Static で参照する（言語切り替えはアプリの再起動で反映するため、
/// 動的な差し替えは持たない）。SetLanguage は App.xaml.cs が起動時に一度だけ呼ぶ。
/// </summary>
public static class Strings
{
    private static readonly ResourceManager Neutral =
        new("ZasWpfTemplate.Resources.Strings", typeof(Strings).Assembly);

    private static ResourceManager _active = Neutral;

    /// <summary>参照先を切り替える。resx が万一見当たらなくても
    /// デフォルトへフォールバックさせる。</summary>
    public static void SetLanguage(string code)
    {
        if (code == Languages.Default)
        {
            _active = Neutral;
            return;
        }

        try
        {
            var rm = new ResourceManager($"ZasWpfTemplate.Resources.Strings.{code}", typeof(Strings).Assembly);
            rm.GetString("Common_Cancel"); // 実在確認を兼ねる。無ければここで MissingManifestResourceException
            _active = rm;
        }
        catch (MissingManifestResourceException)
        {
            _active = Neutral;
        }
        finally
        {
            // UIFont は静的初期化子で作れない（SetLanguage を呼ぶこと自体が型初期化の引き金になり、
            // _active を差し替える前に既定言語で設定される）。切り替えのたびに作り直す。
            _uiFont = null;
        }
    }

    // 未訳のキーは _active 側では null になるだけ（例外にはならない）なので、既定言語 → キー名の順に拾う。
    private static string Get([CallerMemberName] string name = "")
        => _active.GetString(name) ?? Neutral.GetString(name) ?? name;

    /// <summary>UI 全体（ウィンドウの既定 FontFamily）に使うフォント名。訳文ではなく表示設定なので、
    /// 各 Strings.*.resx で個別に決められる（既定は "Yu Gothic UI"）。
    /// 空欄の場合、デフォルト値を指定する。</summary>
    public static string Meta_UIFontFamily
    {
        get
        {
            var value = Get();
            return string.IsNullOrWhiteSpace(value) ? "Yu Gothic UI" : value;
        }
    }

    private static FontFamily? _uiFont;

    /// <summary>XAML の FontFamily へはこちら（FontFamily 型）を渡す。x:Static は型コンバーターを
    /// 通さないため、Meta_UIFontFamily（string）を直接 FontFamily プロパティに書くと、値が正しくても
    /// 「'Yu Gothic UI' は、プロパティ 'FontFamily' の有効な値ではありません」でエラーになる。</summary>
    public static FontFamily UIFont => _uiFont ??= new FontFamily(Meta_UIFontFamily);

    private static FontFamily? _contentFont;

    /// <summary>利用者のデータ（入力欄・プルダウンの値など）を描くフォント。表示中の言語ではなく、既定言語
    /// （Strings.resx）の Meta_UIFontFamily を常に参照する。データは UI の言語に依存しないため。</summary>
    public static FontFamily ContentFont
    {
        get
        {
            if (_contentFont is not null) return _contentFont;
            var value = Neutral.GetString("Meta_UIFontFamily");
            _contentFont = new FontFamily(string.IsNullOrWhiteSpace(value) ? "Yu Gothic UI" : value);
            return _contentFont;
        }
    }

    public static string App_UnsavedCloseTitle => Get();
    public static string App_UnsavedCloseMessage => Get();
    public static string App_ExitWithoutSaving => Get();
    public static string App_Name => Get();
    public static string App_UnsavedTabMessage => Get();
    public static string App_CloseWithoutSaving => Get();

    public static string Common_Cancel => Get();
    public static string Common_Close => Get();
    public static string Common_Minimize => Get();
    public static string Common_Maximize => Get();
    public static string Common_Restore => Get();
    public static string Common_KeepEditing => Get();

    public static string Menu_File => Get();
    public static string Menu_Window => Get();
    public static string Menu_View => Get();
    public static string Menu_Help => Get();
    public static string Menu_Exit => Get();
    public static string Menu_ZoomIn => Get();
    public static string Menu_ZoomOut => Get();
    public static string Menu_About => Get();
    public static string Menu_Bar => Get();

    public static string Main_UnsavedLabel => Get();
    public static string Main_VersionLabel => Get();
    public static string Main_FontScaleStatus => Get();

    public static string Status_Info => Get();
    public static string Status_Success => Get();
    public static string Status_Warning => Get();
    public static string Status_Error => Get();

    public static string Home_Title => Get();
    public static string Home_EmptyTitle => Get();
    public static string Home_EmptyHint => Get();

#if (Memo)
    public static string Memo_Title => Get();
    public static string Memo_ButtonTooltip => Get();
    public static string Memo_Placeholder => Get();
#endif

    public static string Dock_EmptyHint => Get();
    public static string Dock_CloseAreaButton => Get();
    public static string Dock_CloseTabName => Get();

    public static string Overlay_DropToFloatHint => Get();

    public static string Settings_Title => Get();
    public static string Settings_TabGeneral => Get();
    public static string Settings_TabDisplay => Get();
    public static string Settings_ApplyButton => Get();
    public static string Settings_WindowHeading => Get();
    public static string Settings_WidthLabel => Get();
    public static string Settings_HeightLabel => Get();
    public static string Settings_AppliedStatus => Get();
    public static string Settings_UnappliedTitle => Get();
    public static string Settings_UnappliedMessage => Get();
    public static string Settings_DiscardButton => Get();
    public static string Settings_Language => Get();
    public static string Settings_LanguageNote => Get();
    public static string Settings_ThemeLabel => Get();
    public static string Settings_ThemeSystem => Get();
    public static string Settings_ThemeLight => Get();
    public static string Settings_ThemeDark => Get();
    public static string Settings_HighContrastLabel => Get();
    public static string Settings_HighContrastOff => Get();
    public static string Settings_HighContrastOn => Get();
    public static string Settings_HighContrastNote => Get();
    public static string Settings_SystemHighContrastNote => Get();

    public static string Display_Title => Get();
    public static string Display_Note => Get();
    public static string Display_UiScaleLabel => Get();
    public static string Display_UiScaleNote => Get();
    public static string Display_FontSizeLabel => Get();
    public static string Display_FontSizeNote => Get();
    public static string Display_FontLabel => Get();
    public static string Display_FontDefault => Get();
    public static string Display_DensityLabel => Get();
    public static string Display_DensityStandard => Get();
    public static string Display_DensityCompact => Get();

    public static string Error_Title => Get();
    public static string Error_Message => Get();

    public static string About_Message => Get();
}

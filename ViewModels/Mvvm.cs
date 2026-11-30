using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using ZasWpfTemplate.Mediator;
using ZasWpfTemplate.Services;

namespace ZasWpfTemplate.ViewModels;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

/// <summary>
/// 画面 1 枚ぶん（タブ・確認ダイアログ・設定）の描画パラメータの入れ物の基底。
/// 開く・閉じる・どこへ出すかの判断は AppMediator が <see cref="ScreenRegistry"/> を引いて行う。
/// OS ダイアログは OBS のウィンドウキャプチャに映らないため、確認もこの器で画面内に描く。
/// </summary>
public abstract class OverlayViewModel : ViewModelBase
{
    private bool _isActive;

    public string Title { get; protected set; } = "";

    /// <summary>
    /// 行き先を覚えていないとき、本体のタブ束ではなく独立ウィンドウとして開くか。
    /// どちらで開いても、あとからタブを掴んでウィンドウの内と外を行き来させられる。
    /// </summary>
    public bool PrefersFloating => ScreenRegistry.For(Kind).PrefersFloating;

    /// <summary>独立ウィンドウとして出すときの既定の大きさ。</summary>
    public virtual Size FloatSize => new(620, 520);

    /// <summary>
    /// 閉じられない据え置きのタブか（ホーム）。運ぶことはできるので、
    /// ✕ を出さないことだけがここの意味。
    /// </summary>
    public bool IsPinned => ScreenRegistry.For(Kind).IsPinned;

    /// <summary>同じ種類は 1 枚までしか開かない。その同一性の判定と、行き先の記憶のキーに使う。</summary>
    public string Kind => GetType().Name;

    /// <summary>その枠で今表に出ているタブか。<see cref="DockLeaf.Selected"/> だけが書き換える。</summary>
    public bool IsActive
    {
        get => _isActive;
        set => Set(ref _isActive, value);
    }
}

/// <summary>
/// 文字サイズ倍率を DataContext と無関係に参照するための共有状態。
/// Style の Setter やネストした DataTemplate の中など、DataContext が MainViewModel を
/// 辿れない場所からも {x:Static} 経由で FontSize をスケールできるようにする。
/// 設定の適用と Ctrl＋ホイールのたびに AppMediator が Scale を書き戻す。
/// </summary>
public sealed class FontScaleState : ViewModelBase
{
    public static FontScaleState Instance { get; } = new();

    private double _scale = 1.0;
    private Density _density = Density.Standard;
    private double _uiScale = 1.0;
    private FontFamily? _uiFont;

    /// <summary>font-scale。XAML の文字の大きさはこれにバインドし、ScaleFontSizeConverter が
    /// 密度（<see cref="Density"/>）も合わせて引く。</summary>
    public double Scale { get => _scale; set => Set(ref _scale, value); }

    /// <summary>密度を変えたら <see cref="Scale"/> の変更も通知する。文字の大きさのバインドは Scale だけを
    /// 見ているため、通知しないと密度の切り替えが画面に届かない。</summary>
    public Density Density
    {
        get => _density;
        set
        {
            if (!Set(ref _density, value)) return;
            Raise(nameof(Scale));
        }
    }

    /// <summary>ui-scale。各ウィンドウの根の要素に LayoutTransform として掛ける。</summary>
    public double UiScale
    {
        get => _uiScale;
        set
        {
            if (!Set(ref _uiScale, value)) return;
            Raise(nameof(UiScaleTransform));
        }
    }

    public ScaleTransform UiScaleTransform => new(_uiScale, _uiScale);

    /// <summary>font-sans。未設定なら表示言語の既定の書体（Strings.UIFont）。</summary>
    public FontFamily UiFont
    {
        get => _uiFont ?? Resources.Strings.UIFont;
        set => Set(ref _uiFont, value);
    }

    /// <summary>文字スタイルのトークンの大きさ（倍率込み）。</summary>
    public double Size(string token) => TextStyles.Size(token, _density) * _scale;

    /// <summary>文字スタイルのトークンの行高（DIP。倍率込み）。</summary>
    public double LineHeight(string token) => Size(token) * TextStyles.LineHeight(token, _density);
}

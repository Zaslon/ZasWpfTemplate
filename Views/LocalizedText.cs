using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace ZasWpfTemplate.Views;

/// <summary>
/// UI 文字列（Resources/Strings.*.resx）を表示欄に流し込む添付プロパティ群。
///
/// <see cref="ContentProperty"/>／<see cref="HeaderProperty"/> は文字列を自前の TextBlock に包んで置く。
/// ボタンや見出しの中身に素の string を渡すと、Theme.xaml の暗黙の TextBlock スタイルが当たって
/// 文字色が本文色に固定され、親が決めた文字色（塗りのボタンの白など）を継がなくなるため。
///
/// TextBlock 内で他の Run（動的な値など）と混ぜる箇所は、Run ではなく Span に付けること
/// （Run は Inlines を持てない）。あわせて、そこに当てる Style も TargetType="Span" にすること
/// （Themes/Theme.xaml の FieldNote）。WPF の Style は TargetType と要素の型が一致していないと弾かれるので、
/// Span 向けの Style を派生の Run に付けたままにすると、その画面を開いた瞬間に XamlParseException で落ちる。
/// </summary>
public static class LocalizedText
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached("Text", typeof(string), typeof(LocalizedText),
            new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var inlines = d switch
        {
            TextBlock tb => tb.Inlines,
            Span span => span.Inlines,
            _ => null
        };
        if (inlines is null) return;

        inlines.Clear();
        foreach (var inline in Build(e.NewValue as string)) inlines.Add(inline);
    }

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.RegisterAttached("Content", typeof(string), typeof(LocalizedText),
            new PropertyMetadata(null, OnContentChanged));

    public static string? GetContent(DependencyObject element) => (string?)element.GetValue(ContentProperty);

    public static void SetContent(DependencyObject element, string? value) => element.SetValue(ContentProperty, value);

    // Content は既定でも string をそのまま置けば見た目は同じ（ContentPresenter が素の TextBlock を
    // 自動生成して包む）。ここでは Inlines を組んだ TextBlock を明示的に Content へ置き換えるだけなので、
    // アクセスキー（"_"）等の特別な扱いは無いという前提のまま挙動が揃う。
    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ContentControl cc) return;
        cc.Content = BuildTextBlock(e.NewValue as string);
    }

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.RegisterAttached("Header", typeof(string), typeof(LocalizedText),
            new PropertyMetadata(null, OnHeaderChanged));

    public static string? GetHeader(DependencyObject element) => (string?)element.GetValue(HeaderProperty);

    public static void SetHeader(DependencyObject element, string? value) => element.SetValue(HeaderProperty, value);

    private static void OnHeaderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not HeaderedContentControl hc) return;
        hc.Header = BuildTextBlock(e.NewValue as string);
    }

    // ボタンなどの中身にする TextBlock。既定の TextBlock スタイル（Theme.xaml）が当たると文字色が本文色に
    // 固定され、親が決めた文字色（塗りのボタンの白、アクセント色のボタンなど）を継がなくなる。
    // 空のスタイルを明示して既定のスタイルを外し、既定のスタイルが持つ折り返しだけを付け直す。
    private static TextBlock BuildTextBlock(string? text)
    {
        var tb = new TextBlock { Style = new Style(typeof(TextBlock)), TextWrapping = TextWrapping.Wrap };
        foreach (var inline in Build(text)) tb.Inlines.Add(inline);
        return tb;
    }

    private static IEnumerable<Inline> Build(string? text)
    {
        if (string.IsNullOrEmpty(text)) yield break;
        yield return new Run(text);
    }
}

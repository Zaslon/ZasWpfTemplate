using System.Windows.Controls;
using ZasWpfTemplate.Root;

namespace ZasWpfTemplate.Views;

public partial class MemoPanel : UserControl
{
    public MemoPanel() => InitializeComponent();

    private void Body_TextChanged(object sender, TextChangedEventArgs e) => Body.RaiseIntent(IntentKind.MemoEdited);
}

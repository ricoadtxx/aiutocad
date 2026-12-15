using System.Windows.Controls;

namespace Aiutocad.Ui.Chat;

public partial class ChatView : UserControl
{
    public ChatView() => InitializeComponent();

    // Follow new content only when the user is already at the bottom.
    private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is ScrollViewer sv && e.ExtentHeightChange > 0
            && sv.VerticalOffset + sv.ViewportHeight >= sv.ExtentHeight - e.ExtentHeightChange - 1)
        {
            sv.ScrollToBottom();
        }
    }
}

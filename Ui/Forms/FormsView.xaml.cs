using System.Windows.Controls;

namespace Aiutocad.Ui.Forms;

public partial class FormsView : UserControl
{
    public FormsView()
    {
        InitializeComponent();
        // Loaded fires each time the Form tab is shown; the view model reads the drawing only when it has to.
        Loaded += async (_, _) =>
        {
            if (DataContext is FormsViewModel vm)
            {
                await vm.EnsureLoadedAsync(); // does not throw: failures become ListMessage
            }
        };
    }
}

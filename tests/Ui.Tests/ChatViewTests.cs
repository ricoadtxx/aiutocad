using System.Windows;
using Aiutocad.Core.Tools;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public class ChatViewTests
{
    [Fact]
    public void ChatView_dibuat_dan_diukur_tanpa_error()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var path = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json");
                var vm = new ChatViewModel(new FakeLlm(), new ToolRegistry(), new FakeExecutor(FakeExecutor.Ok), new SettingsStore(path), TimeProvider.System);
                var view = new ChatView { DataContext = vm };
                view.Measure(new Size(400, 600));
                view.Arrange(new Rect(0, 0, 400, 600));
                view.UpdateLayout();
            }
            catch (Exception e)
            {
                error = e;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(error);
    }
}

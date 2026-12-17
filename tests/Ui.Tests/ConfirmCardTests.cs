using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiutocad.Core.Tools;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Resources;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public class ConfirmCardTests
{
    private static readonly Texts En = new(CultureInfo.GetCultureInfo("en"));
    private static readonly Texts Id = new(CultureInfo.GetCultureInfo("id"));

    private static ActionPlan Plan(int count = 3, params PlanItem[] warnings) =>
        new("import_points", count, [new PlanItem(ActionPlanKeys.FileName, ["a.csv"])], warnings);

    private static ConfirmCardViewModel Card(ActionPlan? plan = null, Texts? texts = null) => new(plan ?? Plan(), texts ?? En);

    [Fact]
    public async Task Jalankan_selesai_true_status_Confirmed_dan_perintah_nonaktif()
    {
        var card = Card();
        Assert.True(card.IsOpen);
        Assert.False(card.Completion.IsCompleted);
        card.RunCommand.Execute(null);
        Assert.True(await card.Completion);
        Assert.Equal(ConfirmCardState.Confirmed, card.State);
        Assert.False(card.RunCommand.CanExecute(null));
        Assert.False(card.CancelCommand.CanExecute(null));
        Assert.Equal(En["ConfirmStateConfirmed"], card.StateText);
    }

    [Fact]
    public async Task Batal_selesai_false_status_Cancelled()
    {
        var card = Card();
        card.CancelCommand.Execute(null);
        Assert.False(await card.Completion);
        Assert.Equal(ConfirmCardState.Cancelled, card.State);
        Assert.Equal(En["ConfirmStateCancelled"], card.StateText);
    }

    [Fact]
    public async Task Tekan_kedua_kali_diabaikan()
    {
        var card = Card();
        card.RunCommand.Execute(null);
        card.CancelCommand.Execute(null);
        card.RunCommand.Execute(null);
        card.Stop();
        Assert.True(await card.Completion);
        Assert.Equal(ConfirmCardState.Confirmed, card.State);

        var other = Card();
        other.CancelCommand.Execute(null);
        other.RunCommand.Execute(null);
        Assert.False(await other.Completion);
        Assert.Equal(ConfirmCardState.Cancelled, other.State);
    }

    [Fact]
    public void Stop_menutup_kartu_terbuka()
    {
        var card = Card();
        card.Stop();
        Assert.Equal(ConfirmCardState.Stopped, card.State);
        Assert.False(card.RunCommand.CanExecute(null));
        Assert.Equal(En["ConfirmStateStopped"], card.StateText);
    }

    [Fact]
    public void Ringkasan_dan_peringatan_dari_resource_id_dan_en()
    {
        var plan = Plan(2, new PlanItem(ActionPlanKeys.FileName, ["warn.csv"]));
        var en = Card(plan, En);
        Assert.Equal(["File: a.csv"], en.Summary);
        Assert.Equal(["File: warn.csv"], en.Warnings);
        Assert.True(en.HasWarnings);
        Assert.Equal("2 objects will be written to the drawing.", en.ObjectCountText);
        var id = Card(plan, Id);
        Assert.Equal(["Berkas: a.csv"], id.Summary);
        Assert.Equal(Id["ConfirmTitle"], id.Title);
        Assert.False(Card().HasWarnings);
    }

    [Fact]
    public void Kunci_hilang_atau_jumlah_argumen_salah_memakai_teks_umum_tanpa_throw()
    {
        var plan = new ActionPlan("t", 1, [new PlanItem("PlanNotInResources", []), new PlanItem(ActionPlanKeys.FileName, [])], []);
        var card = Card(plan);
        Assert.Equal([En["ConfirmUnknownItem"], En["ConfirmUnknownItem"]], card.Summary);
        Assert.DoesNotContain("PlanNotInResources", string.Join("", card.Summary));
    }

    [Fact]
    public void Ganti_bahasa_menyegarkan_teks()
    {
        var texts = new Texts(CultureInfo.GetCultureInfo("en"));
        var card = Card(texts: texts);
        var raised = new List<string?>();
        card.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        texts.Culture = CultureInfo.GetCultureInfo("id");
        Assert.Contains(nameof(ConfirmCardViewModel.Summary), raised);
        Assert.Equal(["Berkas: a.csv"], card.Summary);
    }

    // --- ChatViewModel ---

    private sealed class Rig : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"));
        public FakeLlm Llm { get; } = new();
        public ChatViewModel Vm { get; }
        public Func<Task<ToolOutcome>> Exec { get; set; } = FakeExecutor.Ok;

        public Rig()
        {
            var store = new SettingsStore(Path.Combine(_dir, "s.json"));
            store.Save(new AppSettings("en", null));
            var tools = new ToolRegistry();
            tools.Add(ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true));
            Vm = new ChatViewModel(Llm, tools, new FakeExecutor(() => Exec()), store, TimeProvider.System);
        }

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        public ConfirmCardViewModel Card => Vm.Messages.Single(m => m.Kind == MessageKind.Confirm).Confirm!;
    }

    [Fact]
    public async Task ConfirmAsync_tidak_memblokir_dan_selesai_saat_Jalankan()
    {
        using var rig = new Rig();
        var task = rig.Vm.ConfirmAsync(Plan(), CancellationToken.None);
        Assert.False(task.IsCompleted);
        Assert.Equal(ConfirmCardState.Open, rig.Card.State);
        rig.Card.RunCommand.Execute(null);
        Assert.True(await task);
    }

    [Fact]
    public async Task ConfirmAsync_Batal_mengembalikan_false()
    {
        using var rig = new Rig();
        var task = rig.Vm.ConfirmAsync(Plan(), CancellationToken.None);
        rig.Card.CancelCommand.Execute(null);
        Assert.False(await task);
    }

    [Fact]
    public async Task ConfirmAsync_Stop_melempar_dan_menutup_kartu()
    {
        using var rig = new Rig();
        using var cts = new CancellationTokenSource();
        var task = rig.Vm.ConfirmAsync(Plan(), cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(ConfirmCardState.Stopped, rig.Card.State);
    }

    [Fact]
    public async Task Alat_penulis_dibatalkan_pengguna_menghentikan_giliran_tanpa_putaran_model_baru()
    {
        using var rig = new Rig();
        rig.Llm.Models["m"] = ["tools"];
        await rig.Vm.RefreshModelsAsync();
        var executed = false;
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rig.Exec = async () =>
        {
            var answer = rig.Vm.ConfirmAsync(Plan(), CancellationToken.None); // the card is added before the first await
            asked.SetResult();
            if (!await answer)
            {
                return new ToolOutcome.UserCancelled();
            }
            executed = true;
            return await FakeExecutor.Ok();
        };
        rig.Llm.Chat = (_, _) => FakeLlm.Call("""{"layer_name":"A","radius":5}""");
        rig.Vm.Input = "draw";
        var run = rig.Vm.SendAsync();
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(run.IsCompleted);
        rig.Card.CancelCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(executed);
        Assert.Equal(1, rig.Llm.ChatCalls);
        Assert.Equal(rig.Vm.Texts["StopCancelled"], rig.Vm.Messages[^1].Text);
        Assert.Equal(ChatStatus.Ready, rig.Vm.Status);
    }

    [Fact]
    public async Task Alat_penulis_dijalankan_setelah_Jalankan_lalu_model_melanjutkan()
    {
        using var rig = new Rig();
        rig.Llm.Models["m"] = ["tools"];
        await rig.Vm.RefreshModelsAsync();
        var executed = false;
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        rig.Exec = async () =>
        {
            var answer = rig.Vm.ConfirmAsync(Plan(), CancellationToken.None);
            asked.SetResult();
            if (!await answer)
            {
                return new ToolOutcome.UserCancelled();
            }
            executed = true;
            return await FakeExecutor.Ok();
        };
        var round = 0;
        rig.Llm.Chat = (_, _) => round++ == 0 ? FakeLlm.Call("""{"layer_name":"A","radius":5}""") : FakeLlm.Say("done");
        rig.Vm.Input = "draw";
        var run = rig.Vm.SendAsync();
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(executed); // nothing is written before Run
        rig.Card.RunCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(executed);
        Assert.Equal(ConfirmCardState.Confirmed, rig.Card.State);
        Assert.Equal(2, rig.Llm.ChatCalls);
        Assert.Equal("done", rig.Vm.Messages[^1].Text);
    }

    [Fact]
    public async Task ConfirmAsync_dengan_token_sudah_batal_tidak_menambah_kartu()
    {
        using var rig = new Rig();
        var before = rig.Vm.Messages.Count;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => rig.Vm.ConfirmAsync(Plan(), new CancellationToken(true)));
        Assert.Equal(before, rig.Vm.Messages.Count);
    }

    // --- View ---

    [Fact]
    public void ChatView_menampilkan_kartu_konfirmasi_di_kedua_tema_dan_tombol_bekerja()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var path = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json");
                var vm = new ChatViewModel(new FakeLlm(), new ToolRegistry(), new FakeExecutor(FakeExecutor.Ok), new SettingsStore(path), TimeProvider.System);
                var card = new ConfirmCardViewModel(Plan(2, new PlanItem(ActionPlanKeys.FileName, ["w.csv"])), vm.Texts);
                vm.Messages.Add(new ChatItem(MessageKind.Confirm, "", confirm: card));
                var view = new ChatView { DataContext = vm };
                foreach (var theme in new[] { UiTheme.Light, UiTheme.Dark })
                {
                    view.Theme = theme;
                    view.Measure(new Size(400, 900));
                    view.Arrange(new Rect(0, 0, 400, 900));
                    view.UpdateLayout();
                }
                var buttons = Find<Button>(view).Where(b => b.DataContext is ConfirmCardViewModel).ToList();
                Assert.Equal(2, buttons.Count);
                Assert.All(buttons, b => Assert.False(string.IsNullOrEmpty((string)b.GetValue(System.Windows.Automation.AutomationProperties.NameProperty))));
                Assert.Contains(Find<TextBlock>(view), t => t.Text == "File: a.csv");
                Assert.Contains(Find<TextBlock>(view), t => t.Text == "File: w.csv");
                buttons.First(b => (string)b.Content == vm.Texts["ConfirmRun"]).Command.Execute(null);
                Assert.Equal(ConfirmCardState.Confirmed, card.State);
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

    private static IEnumerable<T> Find<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t)
            {
                yield return t;
            }
            foreach (var d in Find<T>(child))
            {
                yield return d;
            }
        }
    }
}

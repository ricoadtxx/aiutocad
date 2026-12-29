using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Resources;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public class AskUserCardTests
{
    private static readonly Texts En = new(CultureInfo.GetCultureInfo("en"));

    private static AskUserCardViewModel Card(params Question[] qs) => new(new AskUserParams(qs), En);

    private static Question Num(Quantity q, bool integer = false, double? min = null, double? max = null) =>
        new("n", "Number?", QuestionType.Number, Quantity: q, Integer: integer, Min: min, Max: max);

    private static NumberFieldViewModel NumField(Question q) => (NumberFieldViewModel)Card(q).Questions[0];

    // --- Number ---

    [Theory]
    [InlineData("2,5", 2.5)]
    [InlineData("2.5", 2.5)]
    [InlineData(" -3 ", -3)]
    public void Number_koma_atau_titik_diterima(string text, double expected)
    {
        var f = NumField(Num(Quantity.Length));
        f.Text = text;
        f.SelectedUnit = "m";
        Assert.True(f.IsValid);
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(new NumberAnswer(expected, "m"), a);
        Assert.Equal("", f.ErrorText);
    }

    [Theory]
    [InlineData("1.234,5")]
    [InlineData("abc")]
    [InlineData("1e3")]
    public void Number_tidak_valid_memberi_teks_resource_bukan_teks_Core(string text)
    {
        var f = NumField(Num(Quantity.Length));
        f.Text = text;
        f.SelectedUnit = "m";
        Assert.False(f.IsValid);
        Assert.Equal(En["AskNumberInvalid"], f.ErrorText);
        Assert.False(f.TryGetAnswer(out _));
    }

    [Fact]
    public void Number_kosong_wajib_diisi()
    {
        var f = NumField(Num(Quantity.Length));
        f.SelectedUnit = "m";
        Assert.False(f.IsValid);
        Assert.Equal(En["AskRequired"], f.ErrorText);
    }

    [Fact]
    public void Number_tanpa_satuan_error_satuan_wajib_dan_tidak_ada_satuan_awal()
    {
        var f = NumField(Num(Quantity.Area));
        Assert.Null(f.SelectedUnit);
        f.Text = "5";
        Assert.False(f.IsValid);
        Assert.Equal(En["AskUnitRequired"], f.ErrorText);
        f.SelectedUnit = "ha";
        Assert.True(f.IsValid);
    }

    [Fact]
    public void Daftar_satuan_per_kuantitas_sama_dengan_Core()
    {
        var all = Enum.GetValues<Quantity>().SelectMany(NumberFieldViewModel.UnitsFor).Distinct().ToList();
        foreach (var q in Enum.GetValues<Quantity>().Where(q => q != Quantity.Dimensionless))
        {
            var listed = NumberFieldViewModel.UnitsFor(q);
            Assert.NotEmpty(listed);
            foreach (var u in listed)
            {
                Assert.True(Units.TryResolve(u, q, out var canonical, out _), $"{q}: {u}");
                Assert.Equal(u, canonical);
            }
            foreach (var u in all.Except(listed))
            {
                Assert.False(Units.TryResolve(u, q, out _, out _), $"{q} should not list {u}");
            }
        }
        Assert.Empty(NumberFieldViewModel.UnitsFor(Quantity.Dimensionless));
        Assert.Equal(NumberFieldViewModel.UnitsFor(Quantity.Length), NumberFieldViewModel.UnitsFor(Quantity.Elevation));
    }

    [Fact]
    public void Tanpa_dimensi_tidak_punya_kotak_satuan_dan_jawaban_tanpa_satuan()
    {
        var f = NumField(Num(Quantity.Dimensionless));
        Assert.False(f.HasUnits);
        f.Text = "4";
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(new NumberAnswer(4, null), a);
    }

    [Fact]
    public void Bilangan_bulat_dan_rentang()
    {
        var f = NumField(Num(Quantity.Dimensionless, integer: true, min: 1, max: 10));
        f.Text = "2,5";
        Assert.Equal(En["AskIntegerRequired"], f.ErrorText);
        f.Text = "11";
        Assert.Equal(En.Format("AskOutOfRange", "1", "10"), f.ErrorText);
        f.Text = "0";
        Assert.Equal(En.Format("AskOutOfRange", "1", "10"), f.ErrorText);
        f.Text = "10";
        Assert.True(f.IsValid);
        Assert.Equal("", f.ErrorText);
    }

    [Fact]
    public void Rentang_satu_sisi_dan_format_budaya_UI()
    {
        var id = new Texts(CultureInfo.GetCultureInfo("id"));
        var f = (NumberFieldViewModel)new AskUserCardViewModel(new AskUserParams([Num(Quantity.Dimensionless, min: 1.5)]), id).Questions[0];
        f.Text = "1";
        Assert.Equal(id.Format("AskOutOfRangeMin", "1,5"), f.ErrorText);
        var g = NumField(Num(Quantity.Dimensionless, max: 2.5));
        g.Text = "3";
        Assert.Equal(En.Format("AskOutOfRangeMax", "2.5"), g.ErrorText);
    }

    // --- Choice / MultiChoice / Text / Confirm ---

    [Fact]
    public void Choice_wajib_dan_input_terakhir_menang_sesuai_tampilan()
    {
        var f = (ChoiceFieldViewModel)Card(new Question("c", "Pick?", QuestionType.Choice, ["a", "b"])).Questions[0];
        Assert.False(f.IsValid);
        f.Options[0].IsSelected = true;
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(new ChoiceAnswer("a"), a);
        f.Options[1].IsSelected = true;
        Assert.False(f.Options[0].IsSelected);
        Assert.True(f.TryGetAnswer(out a));
        Assert.Equal(new ChoiceAnswer("b"), a);

        // Typing Other unchecks the radio.
        f.OtherText = "  custom ";
        Assert.True(f.TryGetAnswer(out a));
        Assert.Equal(new ChoiceAnswer("custom"), a);
        Assert.All(f.Options, o => Assert.False(o.IsSelected));

        // Picking an option afterwards clears Other: what is shown is what is sent.
        f.Options[0].IsSelected = true;
        Assert.Equal("", f.OtherText);
        Assert.True(f.TryGetAnswer(out a));
        Assert.Equal(new ChoiceAnswer("a"), a);

        // Blank Other does not uncheck.
        f.OtherText = "  ";
        Assert.True(f.Options[0].IsSelected);
        Assert.True(f.TryGetAnswer(out a));
        Assert.Equal(new ChoiceAnswer("a"), a);
    }

    [Fact]
    public void Choice_hanya_lainnya_valid()
    {
        var f = (ChoiceFieldViewModel)Card(new Question("c", "Pick?", QuestionType.Choice, ["a", "b"])).Questions[0];
        f.OtherText = "x";
        Assert.True(f.IsValid);
    }

    [Fact]
    public void MultiChoice_minimal_satu_nilai_dan_lainnya_ditambahkan()
    {
        var f = (MultiChoiceFieldViewModel)Card(new Question("m", "Pick?", QuestionType.MultiChoice, ["a", "b"])).Questions[0];
        Assert.False(f.IsValid);
        f.Options[0].IsSelected = true;
        f.Options[1].IsSelected = true;
        f.OtherText = "z";
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(["a", "b", "z"], ((MultiChoiceAnswer)a).Values);
        f.Options[0].IsSelected = false;
        f.Options[1].IsSelected = false;
        f.OtherText = "";
        Assert.False(f.IsValid);
        Assert.Equal(En["AskRequired"], f.ErrorText);
        f.OtherText = "a";
        f.Options[0].IsSelected = true;
        Assert.True(f.TryGetAnswer(out a));
        Assert.Equal(["a"], ((MultiChoiceAnswer)a).Values); // duplicate collapsed
    }

    [Fact]
    public void Text_kosong_atau_spasi_tidak_valid()
    {
        var f = (TextFieldViewModel)Card(new Question("t", "Name?", QuestionType.Text)).Questions[0];
        f.Text = "   ";
        Assert.False(f.IsValid);
        Assert.Equal(En["AskRequired"], f.ErrorText);
        f.Text = " abc ";
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(new TextAnswer("abc"), a);
    }

    [Fact]
    public void Confirm_tanpa_nilai_awal()
    {
        var f = (ConfirmFieldViewModel)Card(new Question("k", "OK?", QuestionType.Confirm)).Questions[0];
        Assert.Null(f.Value);
        Assert.False(f.IsYes);
        Assert.False(f.IsNo);
        Assert.False(f.IsValid);
        f.IsNo = true;
        Assert.True(f.TryGetAnswer(out var a));
        Assert.Equal(new ConfirmAnswer(false), a);
        f.IsYes = true;
        Assert.False(f.IsNo);
        Assert.Equal(new ConfirmAnswer(true), ((ConfirmFieldViewModel)f).TryGetAnswer(out a) ? a : null);
    }

    // --- Card ---

    private static AskUserCardViewModel TwoQuestions() => Card(
        new Question("h", "Height?", QuestionType.Number, Quantity: Quantity.Length),
        new Question("ok", "OK?", QuestionType.Confirm));

    [Fact]
    public void Kirim_nonaktif_sampai_semua_valid_dan_validasi_ulang_saat_diubah()
    {
        var card = TwoQuestions();
        var h = (NumberFieldViewModel)card.Questions[0];
        var ok = (ConfirmFieldViewModel)card.Questions[1];
        Assert.False(card.SubmitCommand.CanExecute(null));
        h.Text = "abc";
        h.SelectedUnit = "m";
        ok.IsYes = true;
        Assert.False(card.SubmitCommand.CanExecute(null));
        Assert.Equal(En["AskNumberInvalid"], h.ErrorText);
        h.Text = "2,5";
        Assert.Equal("", h.ErrorText);
        Assert.True(card.SubmitCommand.CanExecute(null));
    }

    [Fact]
    public async Task Kirim_menghasilkan_ToolResult_persis()
    {
        var card = TwoQuestions();
        ((NumberFieldViewModel)card.Questions[0]).Text = "2,5";
        ((NumberFieldViewModel)card.Questions[0]).SelectedUnit = "m";
        ((ConfirmFieldViewModel)card.Questions[1]).IsYes = true;
        card.SubmitCommand.Execute(null);
        var done = Assert.IsType<ToolOutcome.Completed>(await card.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal("""{"answers":{"h":{"value":2.5,"unit":"m"},"ok":true}}""", done.Result.Data!.ToJsonString());
        Assert.Equal(AskCardState.Submitted, card.State);
    }

    [Fact]
    public async Task Jawaban_bisa_diubah_sebelum_kirim()
    {
        var card = Card(new Question("t", "Name?", QuestionType.Text));
        var t = (TextFieldViewModel)card.Questions[0];
        t.Text = "a";
        t.Text = "b";
        card.SubmitCommand.Execute(null);
        var done = (ToolOutcome.Completed)await card.Completion;
        Assert.Equal("""{"answers":{"t":"b"}}""", done.Result.Data!.ToJsonString());
    }

    [Fact]
    public async Task Batal_memberi_UserCancelled()
    {
        var card = TwoQuestions();
        card.CancelCommand.Execute(null);
        Assert.IsType<ToolOutcome.UserCancelled>(await card.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(AskCardState.Cancelled, card.State);
        Assert.Equal(En["AskStateCancelled"], card.StateText);
    }

    [Fact]
    public async Task Isian_read_only_setelah_kirim_atau_batal()
    {
        var card = Card(new Question("t", "Name?", QuestionType.Text));
        var t = (TextFieldViewModel)card.Questions[0];
        Assert.False(t.IsReadOnly);
        t.Text = "a";
        card.SubmitCommand.Execute(null);
        await card.Completion;
        Assert.True(t.IsReadOnly);
        t.Text = "changed";
        Assert.Equal("a", t.Text);
        Assert.False(card.SubmitCommand.CanExecute(null));
        Assert.Equal(En["AskStateAnswered"], card.StateText);

        var c2 = Card(new Question("k", "OK?", QuestionType.Confirm));
        c2.CancelCommand.Execute(null);
        var k = (ConfirmFieldViewModel)c2.Questions[0];
        k.IsYes = true;
        Assert.Null(k.Value);
    }

    [Fact]
    public void Stop_menutup_kartu_tanpa_menyelesaikan_hasil()
    {
        var card = TwoQuestions();
        card.Stop();
        Assert.Equal(AskCardState.Stopped, card.State);
        Assert.False(card.Completion.IsCompleted);
        Assert.True(card.Questions.All(q => q.IsReadOnly));
        Assert.Equal(En["AskStateStopped"], card.StateText);
    }

    // --- pick_in_drawing ---

    private sealed class FakePicker : IPointPicker
    {
        public TaskCompletionSource<PickResult> Next { get; set; } = new();

        public CancellationToken Token { get; private set; }

        public Task<PickResult> PickPointAsync(string prompt, CancellationToken ct)
        {
            Token = ct;
            return Next.Task;
        }
    }

    private static (AskUserCardViewModel card, PointFieldViewModel field) PointCard(IPointPicker? picker)
    {
        var card = new AskUserCardViewModel(new AskUserParams([new Question("p", "Where?", QuestionType.PickInDrawing)]), En, picker);
        return (card, (PointFieldViewModel)card.Questions[0]);
    }

    [Fact]
    public void Pick_mengisi_isian_tanpa_mengirim()
    {
        var picker = new FakePicker();
        var (card, f) = PointCard(picker);
        f.Text = "1, 2";
        f.PickCommand.Execute(null);
        Assert.False(f.PickCommand.CanExecute(null)); // one pick at a time
        Assert.False(card.SubmitCommand.CanExecute(null)); // no answer while the drawing still waits for a point
        picker.Next.SetResult(new PickResult.Point(100.5, -2));
        Assert.Equal("100.5, -2", f.Text);
        Assert.True(f.PickCommand.CanExecute(null));
        Assert.Equal(AskCardState.Open, card.State);
        Assert.False(card.Completion.IsCompleted);
        Assert.True(card.SubmitCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(null, "AskPickCancelled")]
    [InlineData(PickFailure.NoDocument, "AskPickNoDocument")]
    [InlineData(PickFailure.Busy, "AskPickBusy")]
    [InlineData(PickFailure.Error, "AskPickFailed")]
    public void Pick_batal_atau_gagal_kartu_tetap_terbuka(PickFailure? failure, string key)
    {
        var picker = new FakePicker();
        var (card, f) = PointCard(picker);
        f.Text = "1, 2";
        f.PickCommand.Execute(null);
        picker.Next.SetResult(failure is { } r ? new PickResult.Failed(r) : new PickResult.Cancelled());
        Assert.Equal("1, 2", f.Text);
        Assert.Equal(En[key], f.StatusText);
        Assert.Equal(AskCardState.Open, card.State);
        Assert.True(f.PickCommand.CanExecute(null));
    }

    [Fact]
    public void Pick_hasil_terlambat_setelah_Stop_diabaikan()
    {
        var picker = new FakePicker();
        var (card, f) = PointCard(picker);
        f.PickCommand.Execute(null);
        card.Stop();
        Assert.True(picker.Token.IsCancellationRequested);
        picker.Next.SetResult(new PickResult.Point(1, 2));
        Assert.Equal("", f.Text);
        Assert.Equal("", f.StatusText);
        Assert.Equal("", f.ErrorText);
        Assert.False(f.PickCommand.CanExecute(null));
    }

    [Fact]
    public void Pick_tanpa_picker_tombol_tersembunyi()
    {
        var (_, f) = PointCard(null);
        Assert.False(f.CanPick);
        Assert.False(f.PickCommand.CanExecute(null));
    }

    [Fact]
    public async Task Koordinat_ketikan_divalidasi_dan_dikirim()
    {
        var (card, f) = PointCard(null);
        f.Text = "1,5";
        Assert.Equal(En["AskPointInvalid"], f.ErrorText);
        f.Text = "20000000 0";
        Assert.Equal(En.Format("AskPointOutOfRange", "10000000"), f.ErrorText);
        Assert.False(card.SubmitCommand.CanExecute(null));
        f.Text = "1.5 2";
        card.SubmitCommand.Execute(null);
        var done = (ToolOutcome.Completed)await card.Completion;
        Assert.Equal("""{"answers":{"p":[1.5,2]}}""", done.Result.Data!.ToJsonString());
    }

    // --- ChatViewModel integration ---

    private const string AskCall = """{"questions":[{"id":"h","prompt":"Height?","type":"number","quantity":"length"}]}""";

    private sealed class Rig : IDisposable
    {
        private readonly string _dir = TestTemp.NewDir();
        public FakeLlm Llm { get; } = new();
        public List<ChatRequest> Requests { get; } = [];
        public int ExecutorCalls { get; private set; }
        public ChatViewModel Vm { get; private set; } = null!;
        public Func<ChatRequest, CancellationToken, IAsyncEnumerable<ChatEvent>> Script { get; set; } = null!;

        public async Task Init()
        {
            Llm.Models["m"] = ["tools"];
            Llm.Chat = (r, ct) =>
            {
                Requests.Add(r);
                return Script(r, ct);
            };
            var store = new SettingsStore(Path.Combine(_dir, "s.json"));
            store.Save(new AppSettings("en", null));
            var tools = new ToolRegistry();
            tools.Add(AskUserTool.Definition);
            tools.Add(ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true));
            Vm = new ChatViewModel(Llm, tools, new FakeExecutor(() => { ExecutorCalls++; return FakeExecutor.Ok(); }), store, TimeProvider.System);
            await Vm.RefreshModelsAsync();
        }

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        public static async IAsyncEnumerable<ChatEvent> Calls(string name, string json)
        {
            await Task.Yield();
            yield return new ToolCallsReceived([new LlmToolCall(name, JsonDocument.Parse(json).RootElement.Clone())]);
        }

        public AskUserCardViewModel WaitCard() => Vm.Messages.Single(m => m.Kind == MessageKind.Ask).Card!;
    }

    private static async Task<(Rig rig, Task run)> Waiting()
    {
        var rig = new Rig();
        await rig.Init();
        rig.Script = (r, _) => rig.Requests.Count == 1 ? Rig.Calls("ask_user", AskCall) : FakeLlm.Say("done");
        rig.Vm.Input = "draw";
        var run = rig.Vm.SendAsync();
        var spin = 0;
        while (!rig.Vm.Messages.Any(m => m.Kind == MessageKind.Ask) && spin++ < 500)
        {
            await Task.Delay(10);
        }
        return (rig, run);
    }

    [Fact]
    public async Task Model_memanggil_ask_user_kartu_muncul_dan_tidak_memblokir()
    {
        var (rig, run) = await Waiting();
        using var _ = rig;
        Assert.False(run.IsCompleted);
        Assert.Equal(ChatStatus.Busy, rig.Vm.Status);
        Assert.True(rig.Vm.StopCommand.CanExecute(null));
        Assert.Equal(AskCardState.Open, rig.WaitCard().State);
        Assert.Equal(0, rig.ExecutorCalls);
        rig.Vm.StopCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Kirim_melanjutkan_loop_dan_hasil_masuk_ke_permintaan_berikutnya()
    {
        var (rig, run) = await Waiting();
        using var _ = rig;
        var card = rig.WaitCard();
        var h = (NumberFieldViewModel)card.Questions[0];
        h.Text = "2,5";
        h.SelectedUnit = "m";
        card.SubmitCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(2, rig.Requests.Count);
        var tool = rig.Requests[1].Messages.Last(m => m.Role == ChatRole.Tool);
        Assert.Equal("ask_user", tool.ToolName);
        Assert.Equal("""{"ok":true,"data":{"answers":{"h":{"value":2.5,"unit":"m"}}}}""", tool.Content);
        Assert.Equal(ChatStatus.Ready, rig.Vm.Status);
    }

    [Fact]
    public async Task Batal_menghentikan_giliran_tanpa_permintaan_model_baru()
    {
        var (rig, run) = await Waiting();
        using var _ = rig;
        rig.WaitCard().CancelCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1, rig.Llm.ChatCalls);
        Assert.Equal(rig.Vm.Texts["StopCancelled"], rig.Vm.Messages[^1].Text);
        Assert.Equal(ChatStatus.Ready, rig.Vm.Status);
    }

    [Fact]
    public async Task Hentikan_saat_kartu_terbuka_menutup_kartu()
    {
        var (rig, run) = await Waiting();
        using var _ = rig;
        var card = rig.WaitCard();
        rig.Vm.StopCommand.Execute(null);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(AskCardState.Stopped, card.State);
        Assert.Equal(rig.Vm.Texts["StopCancelled"], rig.Vm.Messages[^1].Text);
        Assert.Equal(ChatStatus.Ready, rig.Vm.Status);
        Assert.Equal(1, rig.Llm.ChatCalls);
    }

    [Fact]
    public async Task Alat_lain_tetap_ke_executor_yang_disuntikkan()
    {
        using var rig = new Rig();
        await rig.Init();
        rig.Script = (_, _) => rig.Requests.Count == 1 ? Rig.Calls("draw_circle", """{"layer_name":"A","radius":5}""") : FakeLlm.Say("ok");
        rig.Vm.Input = "go";
        await rig.Vm.SendAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(1, rig.ExecutorCalls);
        Assert.DoesNotContain(rig.Vm.Messages, m => m.Kind == MessageKind.Ask);
    }

    // --- View ---

    [Fact]
    public void ChatView_menampilkan_kartu_semua_jenis_tanpa_error()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var path = Path.Combine(TestTemp.NewDir(), "s.json");
                var vm = new ChatViewModel(new FakeLlm(), new ToolRegistry(), new FakeExecutor(FakeExecutor.Ok), new SettingsStore(path), TimeProvider.System);
                var card = Card(
                    new Question("c", "Pick?", QuestionType.Choice, ["a", "b"]),
                    new Question("m", "Pick many?", QuestionType.MultiChoice, ["a", "b"]),
                    new Question("n", "Height?", QuestionType.Number, Quantity: Quantity.Length),
                    new Question("t", "Name?", QuestionType.Text),
                    new Question("k", "OK?", QuestionType.Confirm));
                vm.Messages.Add(new ChatItem(MessageKind.Ask, "", card));
                var view = new ChatView { DataContext = vm };
                view.Measure(new Size(400, 900));
                view.Arrange(new Rect(0, 0, 400, 900));
                view.UpdateLayout();

                // Drive the real controls: proves each binding writes back to the view model.
                Assert.False(card.SubmitCommand.CanExecute(null));
                Find<RadioButton>(view).First(r => r.DataContext is AskOption).IsChecked = true;
                Find<CheckBox>(view).First(c => c.DataContext is AskOption).IsChecked = true;
                Find<TextBox>(view).Single(t => t.DataContext is NumberFieldViewModel).Text = "2,5";
                Find<ComboBox>(view).Single(c => c.DataContext is NumberFieldViewModel).SelectedItem = "m";
                Find<TextBox>(view).First(t => t.DataContext is TextFieldViewModel).Text = "abc";
                Find<RadioButton>(view).First(r => r.DataContext is ConfirmFieldViewModel).IsChecked = true;
                Assert.True(card.SubmitCommand.CanExecute(null));
                Assert.Equal("m", ((NumberFieldViewModel)card.Questions[2]).SelectedUnit);
                Assert.Equal(true, ((ConfirmFieldViewModel)card.Questions[4]).Value);

                ((NumberFieldViewModel)card.Questions[2]).Text = "x";
                card.Stop();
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

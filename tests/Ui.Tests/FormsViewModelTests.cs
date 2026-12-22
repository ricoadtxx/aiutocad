using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Survey;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Core.Tools.Survey;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Forms;
using Aiutocad.Ui.Resources;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public class FormsViewModelTests
{
    private sealed class FormExecutor : IToolExecutor
    {
        public List<(ToolDefinition Tool, object Parameters)> Calls { get; } = [];

        public ToolResult Layers { get; set; } = QueryShaping.LayersResult(QueryShaping.ShapeLayers(
        [
            new LayerInfo("BANGUNAN", "1", true, false, false, 4),
            new LayerInfo("0", "7", true, false, false, 0),
        ]));

        public ToolResult Civil { get; set; } = QueryShaping.CivilResult(new CivilObjects(
            [new CivilSurface("EG", "TIN"), new CivilSurface("FG", "TIN")], [], [new CivilPointGroup("Survei", 12)]));

        public Func<CancellationToken, Task<ToolOutcome>> Run { get; set; } = _ => Done(ToolResult.Success(null));

        public IEnumerable<object> Writes => Calls.Where(c => c.Parameters is not NoParams).Select(c => c.Parameters);

        public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct)
        {
            Calls.Add((tool, parameters));
            return tool == QueryTools.ListLayers ? Done(Layers) : tool == QueryTools.ListCivilObjects ? Done(Civil) : Run(ct);
        }

        public static Task<ToolOutcome> Done(ToolResult result) => Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(result));
    }

    private readonly FormExecutor _exec = new();
    private readonly BusyState _busy = new();
    private readonly Texts _texts = new(CultureInfo.GetCultureInfo("en"));

    private async Task<FormsViewModel> Loaded(FormTask task)
    {
        var vm = new FormsViewModel(_exec, _busy, _texts);
        await vm.EnsureLoadedAsync();
        vm.SelectedTask = vm.Tasks.Single(t => t.Value == task);
        return vm;
    }

    [Fact]
    public async Task Daftar_dibaca_dari_hasil_list_layers_dan_list_civil_objects_sekali()
    {
        var vm = await Loaded(FormTask.MeasureArea);
        await vm.EnsureLoadedAsync();
        Assert.Equal(["0", "BANGUNAN"], vm.Layers);
        Assert.Equal(["EG", "FG"], vm.Surfaces);
        Assert.Equal(["Survei"], vm.PointGroups);
        Assert.Equal([null, "Survei"], vm.PointGroupChoices.Select(c => c.Value));
        Assert.Equal("All points", vm.PointGroupChoices[0].Label);
        Assert.False(vm.LayersTruncated);
        Assert.False(vm.HasListMessage);
        Assert.Equal(2, _exec.Calls.Count);
    }

    [Fact]
    public async Task AutoCAD_biasa_menampilkan_pesan_tool_dan_layer_tetap_ada()
    {
        _exec.Civil = ToolResult.Failure([new ToolError("$", "Civil 3D is not available.")]);
        var vm = await Loaded(FormTask.ExportPoints);
        Assert.Equal("Civil 3D is not available.", vm.ListMessage);
        Assert.NotEmpty(vm.Layers);
        Assert.Empty(vm.Surfaces);
    }

    [Fact]
    public async Task Ekspor_mengirim_parameter_dan_semua_titik_menjadi_null()
    {
        var vm = await Loaded(FormTask.ExportPoints);
        vm.Path = @" C:\data\titik.csv ";
        await vm.RunAsync();
        vm.SelectedPointGroupChoice = vm.PointGroupChoices[1];
        vm.SelectedFormat = vm.Formats[1];
        vm.Overwrite = true;
        await vm.RunAsync();

        Assert.Equal(
            [
                new ExportPointsCsvParams(@"C:\data\titik.csv", PointCsvFormat.Pnezd),
                new ExportPointsCsvParams(@"C:\data\titik.csv", PointCsvFormat.Penzd, "Survei", true),
            ],
            _exec.Writes);
        Assert.All(_exec.Calls.Skip(2), c => Assert.Same(SurveyTools.ExportPointsCsv, c.Tool));
    }

    [Fact]
    public async Task Volume_luas_dan_TIN_mengirim_parameter_yang_benar()
    {
        var vm = await Loaded(FormTask.ComputeVolume);
        (vm.BaseSurface, vm.ComparisonSurface, vm.VolumeName) = ("EG", "FG", "VOL");
        await vm.RunAsync();
        vm.SelectedTask = vm.Tasks[2];
        vm.Layer = "BANGUNAN";
        await vm.RunAsync();
        vm.SelectedObjectType = vm.ObjectTypes.Single(t => t.Value == "HATCH");
        await vm.RunAsync();
        vm.SelectedTask = vm.Tasks[3];
        (vm.TinPointGroup, vm.SurfaceName) = ("Survei", "EG2");
        await vm.RunAsync();

        Assert.Equal(
            new object[]
            {
                new ComputeVolumeParams("EG", "FG", "VOL"),
                new MeasureAreaParams("BANGUNAN"),
                new MeasureAreaParams("BANGUNAN", "HATCH"),
                new CreateTinSurfaceParams("EG2", "Survei"),
            },
            _exec.Writes);
    }

    [Theory]
    [InlineData(FormTask.ExportPoints)]
    [InlineData(FormTask.ComputeVolume)]
    [InlineData(FormTask.MeasureArea)]
    [InlineData(FormTask.CreateTin)]
    public async Task Isian_kosong_tidak_pernah_memanggil_executor(FormTask task)
    {
        var vm = await Loaded(task);
        await vm.RunAsync();
        Assert.Empty(_exec.Writes);
        Assert.True(vm.ResultIsError);
        Assert.Contains("Invalid field", vm.ResultText);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Batal_di_kartu_konfirmasi_menampilkan_dibatalkan_tanpa_hasil()
    {
        var vm = await Loaded(FormTask.CreateTin);
        _exec.Run = async ct => await vm.ConfirmAsync(SurveyRules.CreateTinPlan("EG2", "Survei", 12), ct)
            ? new ToolOutcome.Completed(ToolResult.Success(null))
            : new ToolOutcome.UserCancelled();
        (vm.TinPointGroup, vm.SurfaceName) = ("Survei", "EG2");
        var run = vm.RunAsync();
        Assert.True(_busy.IsBusy);
        Assert.False(vm.RunCommand.CanExecute(null));
        vm.Confirm!.CancelCommand.Execute(null);
        await run.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Cancelled.", vm.ResultText);
        Assert.Equal(ConfirmCardState.Cancelled, vm.Confirm.State);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Reset_saat_menunggu_kartu_menutup_kartu_dan_mengosongkan_pilihan()
    {
        var vm = await Loaded(FormTask.CreateTin);
        ConfirmCardViewModel? card = null;
        _exec.Run = async ct =>
        {
            var confirmed = vm.ConfirmAsync(SurveyRules.CreateTinPlan("EG2", "Survei", 12), ct);
            card = vm.Confirm;
            await confirmed;
            return new ToolOutcome.UserCancelled();
        };
        (vm.TinPointGroup, vm.SurfaceName) = ("Survei", "EG2");
        var run = vm.RunAsync();
        vm.Reset();
        await run.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ConfirmCardState.Stopped, card!.State);
        Assert.Null(vm.TinPointGroup);
        Assert.Empty(vm.PointGroups);
        Assert.True(vm.HasListMessage);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Stop_saat_menunggu_kartu_menutup_kartu_dan_melepas_sibuk()
    {
        var vm = await Loaded(FormTask.ExportPoints);
        _exec.Run = async ct => await vm.ConfirmAsync(SurveyRules.OverwritePlan(@"C:\t.csv", 12), ct)
            ? new ToolOutcome.Completed(ToolResult.Success(null))
            : new ToolOutcome.UserCancelled();
        vm.Path = @"C:\t.csv";
        var run = vm.RunAsync();
        var card = vm.Confirm!;
        vm.Stop();
        await run.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ConfirmCardState.Stopped, card.State);
        Assert.Equal("Cancelled.", vm.ResultText);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Setelah_reset_daftar_dibaca_lagi_saat_tab_tampil()
    {
        var vm = await Loaded(FormTask.ComputeVolume);
        vm.Reset();
        Assert.Empty(vm.Surfaces);
        await vm.EnsureLoadedAsync();
        Assert.Equal(["EG", "FG"], vm.Surfaces);
        Assert.Equal(4, _exec.Calls.Count);
    }

    [Fact]
    public async Task Tab_dibuka_saat_chat_sibuk_memuat_daftar_setelah_chat_selesai()
    {
        var vm = new FormsViewModel(_exec, _busy, _texts);
        Assert.True(_busy.TryEnter());
        await vm.EnsureLoadedAsync();
        Assert.Empty(_exec.Calls);
        _busy.Exit();
        Assert.Equal(["EG", "FG"], vm.Surfaces);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Daftar_civil_terpotong_disebut_di_pesan_daftar()
    {
        _exec.Civil = QueryShaping.CivilResult(new CivilObjects(
            [.. Enumerable.Range(0, QueryShaping.MaxItems + 1).Select(i => new CivilSurface("S" + i, "TIN"))], [], []));
        var vm = await Loaded(FormTask.ComputeVolume);
        Assert.Equal(QueryShaping.MaxItems, vm.Surfaces.Count);
        Assert.Contains("only the first 200", vm.ListMessage);
    }

    [Fact]
    public async Task Point_group_yang_hilang_tidak_diganti_semua_titik()
    {
        var vm = await Loaded(FormTask.ExportPoints);
        vm.SelectedPointGroupChoice = vm.PointGroupChoices[1];
        _exec.Civil = QueryShaping.CivilResult(new CivilObjects([], [], []));
        await vm.ReloadAsync();
        Assert.Equal("Survei", vm.SelectedPointGroupChoice.Value);
    }

    [Fact]
    public async Task Daftar_layer_terpotong_boleh_diketik_dan_input_terakhir_menang()
    {
        _exec.Layers = ToolResult.Success(System.Text.Json.Nodes.JsonNode.Parse(
            """{"layers":[{"name":"A"}],"default_layers_by_color":{},"truncated":true}"""));
        var vm = await Loaded(FormTask.MeasureArea);
        Assert.True(vm.LayersTruncated);
        vm.Layer = "A";
        vm.TypedLayer = "Z-99";
        vm.Layer = null; // what the combo box may write back
        await vm.RunAsync();
        vm.Layer = "A";
        await vm.RunAsync();

        Assert.Equal([new MeasureAreaParams("Z-99"), new MeasureAreaParams("A")], _exec.Writes);
        Assert.Equal("", vm.TypedLayer);
    }

    [Fact]
    public async Task Ganti_tugas_saat_kartu_menunggu_tidak_mengubah_jenis_ringkasan()
    {
        var vm = await Loaded(FormTask.ComputeVolume);
        var gate = new TaskCompletionSource<ToolOutcome>();
        _exec.Run = _ => gate.Task;
        (vm.BaseSurface, vm.ComparisonSurface, vm.VolumeName) = ("EG", "FG", "VOL");
        var run = vm.RunAsync();
        vm.SelectedTask = vm.Tasks[2];
        gate.SetResult(new ToolOutcome.Completed(SurveyRules.VolumeResult("VOL", "EG", "FG", 1, 2, 1, 6)));
        await run.WaitAsync(TestContext.Current.CancellationToken);

        Assert.StartsWith("Volume surface VOL: cut 1 m3", vm.ResultText);
    }

    [Fact]
    public async Task Ringkasan_luas_memakai_satuan_hasil_tool()
    {
        var vm = await Loaded(FormTask.MeasureArea);
        _exec.Run = _ => FormExecutor.Done(SurveyRules.AreaResult("BANGUNAN", [new AreaObject("1A", "CIRCLE", 1234.5, 40)], 2, 0, 6));
        vm.Layer = "BANGUNAN";
        await vm.RunAsync();

        Assert.Contains("total area 1,234.5 m2, total perimeter 40 m.", vm.ResultText);
        Assert.Contains("2 open objects", vm.ResultText);
        Assert.DoesNotContain("unit is unknown", vm.ResultText);
        _texts.Culture = CultureInfo.GetCultureInfo("id");
        Assert.Contains("total luas 1.234,5 m2", vm.ResultText);
    }

    [Fact]
    public async Task Ringkasan_tanpa_satuan_menyebut_tidak_diketahui_beserta_catatan()
    {
        var vm = await Loaded(FormTask.ComputeVolume);
        _exec.Run = _ => FormExecutor.Done(SurveyRules.VolumeResult("VOL", "EG", "FG", 0, 200, 200, Units.InsunitsConflict));
        (vm.BaseSurface, vm.ComparisonSurface, vm.VolumeName) = ("EG", "FG", "VOL");
        await vm.RunAsync();

        Assert.Contains("cut 0, fill 200, net (fill - cut) 200.", vm.ResultText);
        Assert.Contains("unit is unknown", vm.ResultText);
        Assert.Contains(Units.ConflictNote, vm.ResultText);
    }

    [Fact]
    public async Task Ringkasan_surface_baru_dan_ekspor()
    {
        var vm = await Loaded(FormTask.CreateTin);
        _exec.Run = _ => FormExecutor.Done(SurveyRules.StatsResult(new SurfaceStats("EG2", "TIN", 12, 1.5, 3, 2, 100, 101, 18), 6));
        (vm.TinPointGroup, vm.SurfaceName) = ("Survei", "EG2");
        await vm.RunAsync();
        Assert.Contains("Surface EG2: 12 points, 18 triangles.", vm.ResultText);
        Assert.Contains("minimum 1.5 m, maximum 3 m", vm.ResultText);
        Assert.Contains("2D area 100 m2", vm.ResultText);
        Assert.Equal(4, _exec.Calls.Count(c => c.Parameters is NoParams)); // lists reread after a write

        vm.SelectedTask = vm.Tasks[0];
        _exec.Run = _ => FormExecutor.Done(SurveyRules.ExportResult(@"C:\t.csv", 12, PointCsvFormat.Pnezd, 6));
        vm.Path = @"C:\t.csv";
        await vm.RunAsync();
        Assert.Equal(@"12 points written to C:\t.csv", vm.ResultText);
    }

    [Fact]
    public async Task Kegagalan_tool_dan_exception_tidak_melempar()
    {
        var vm = await Loaded(FormTask.MeasureArea);
        vm.Layer = "BANGUNAN";
        _exec.Run = _ => FormExecutor.Done(ToolResult.Failure([new ToolError("$.layer", "Layer not found.")]));
        await vm.RunAsync();
        Assert.Equal("The tool refused:\nLayer not found.", vm.ResultText);
        Assert.True(vm.ResultIsError);
        _exec.Run = _ => throw new InvalidOperationException("raw");
        await vm.RunAsync();
        Assert.Equal(_texts["ErrorUnexpected"], vm.ResultText);
        Assert.False(_busy.IsBusy);
    }

    [Fact]
    public async Task Chat_dan_form_tidak_berjalan_bersamaan()
    {
        var llm = new FakeLlm { Chat = (_, ct) => Forever(ct) };
        llm.Models["m"] = ["tools"];
        var store = new SettingsStore(Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json"));
        var chat = new ChatViewModel(llm, new ToolRegistry(), _exec, store, TimeProvider.System, _busy);
        await chat.RefreshModelsAsync();
        var vm = await Loaded(FormTask.MeasureArea);
        vm.Layer = "BANGUNAN";
        chat.Input = "halo";

        var send = chat.SendAsync();
        Assert.False(vm.RunCommand.CanExecute(null));
        Assert.False(vm.ReloadCommand.CanExecute(null));
        await vm.RunAsync();
        Assert.Empty(_exec.Writes);
        chat.StopCommand.Execute(null);
        await send.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(vm.RunCommand.CanExecute(null));

        var gate = new TaskCompletionSource<ToolOutcome>();
        _exec.Run = _ => gate.Task;
        var run = vm.RunAsync();
        chat.Input = "halo lagi";
        Assert.False(chat.SendCommand.CanExecute(null));
        await chat.SendAsync();
        Assert.Equal(1, llm.ChatCalls);
        gate.SetResult(new ToolOutcome.UserCancelled());
        await run.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(chat.SendCommand.CanExecute(null));

        static async IAsyncEnumerable<ChatEvent> Forever([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct);
            yield break;
        }
    }

    [Fact]
    public async Task Tab_form_dirender_dengan_kartu_konfirmasi_tema_dan_nama_aksesibilitas()
    {
        var vm = await Loaded(FormTask.CreateTin);
        _ = vm.ConfirmAsync(SurveyRules.CreateTinPlan("EG2", "Survei", 12), TestContext.Current.CancellationToken);
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var path = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json");
                var chat = new ChatViewModel(new FakeLlm(), new ToolRegistry(), _exec, new SettingsStore(path), TimeProvider.System);
                var view = new ChatView { DataContext = chat, Forms = vm, Theme = UiTheme.Dark };
                view.Measure(new Size(360, 600));
                view.Arrange(new Rect(0, 0, 360, 600));
                view.UpdateLayout();
                var tabs = Find<TabControl>(view).Single();
                Assert.Equal(2, tabs.Items.Count);
                tabs.SelectedIndex = 1;
                view.UpdateLayout();

                var buttons = Find<Button>(view).Where(b => b.IsVisible || b.ActualWidth > 0).ToList();
                Assert.Contains(buttons, b => b.Command == vm.RunCommand);
                Assert.Contains(buttons, b => b.Command == vm.Confirm!.RunCommand);
                var inputs = Find<Control>(view).Where(c => c is Button or ComboBox or TextBox && c.ActualWidth > 0 && c.TemplatedParent is not ScrollViewer);
                Assert.All(inputs, c => Assert.False(string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(c)), c.GetType().Name));
                Assert.Equal(view.FindResource("Aiu.Foreground"), Find<ComboBox>(view).First().Foreground);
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

    private static IEnumerable<T> Find<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T t)
            {
                yield return t;
            }
            foreach (var deeper in Find<T>(child))
            {
                yield return deeper;
            }
        }
    }
}

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Aiutocad.Core.Tools;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public sealed record CircleParams(string LayerName, double Radius) : IToolParameters
{
    public IReadOnlyList<ToolError> Validate() => [];
}

internal sealed class FakeLlm : ILlmProvider
{
    public Dictionary<string, string[]> Models { get; } = [];
    public Exception? ListError { get; set; }
    public Func<ChatRequest, CancellationToken, IAsyncEnumerable<ChatEvent>> Chat { get; set; } = (_, _) => Say("ok");
    public int ChatCalls { get; private set; }

    public Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct) =>
        ListError is null ? Task.FromResult<IReadOnlyList<string>>([.. Models.Keys]) : Task.FromException<IReadOnlyList<string>>(ListError);

    public Task<ModelInfo> GetModelInfoAsync(string model, CancellationToken ct) =>
        Task.FromResult(new ModelInfo(model, Models[model]));

    public IAsyncEnumerable<ChatEvent> ChatStreamAsync(ChatRequest request, CancellationToken ct)
    {
        ChatCalls++;
        return Chat(request, ct);
    }

    public static async IAsyncEnumerable<ChatEvent> Say(params string[] parts)
    {
        foreach (var p in parts)
        {
            await Task.Yield();
            yield return new ContentDelta(p);
        }
    }

    public static async IAsyncEnumerable<ChatEvent> Call(string json)
    {
        await Task.Yield();
        yield return new ToolCallsReceived([new LlmToolCall("draw_circle", JsonDocument.Parse(json).RootElement.Clone())]);
    }
}

internal sealed class FakeExecutor(Func<Task<ToolOutcome>> run) : IToolExecutor
{
    public Task<ToolOutcome> ExecuteAsync(ToolDefinition tool, object parameters, CancellationToken ct) => run();

    public static Task<ToolOutcome> Ok() =>
        Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(ToolResult.Success(null)));
}

internal sealed class FakeTime : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _ticks;

    public void Advance(TimeSpan by) => _ticks += by.Ticks;
}

public sealed class ChatViewModelTests : IDisposable
{
    private const string ValidCall = """{"layer_name":"A","radius":5}""";
    private const string InvalidCall = """{"layer_name":"A","radius":"abc"}""";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"));
    private readonly FakeLlm _llm = new();
    private readonly FakeTime _time = new();
    private readonly SettingsStore _store;
    private Func<Task<ToolOutcome>> _exec = FakeExecutor.Ok;

    public ChatViewModelTests() => _store = new SettingsStore(Path.Combine(_dir, "settings.json"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private ChatViewModel Make(string? savedModel = null, string language = "en")
    {
        _store.Save(new AppSettings(language, savedModel));
        var tools = new ToolRegistry();
        tools.Add(ToolDefinition.Create<CircleParams>("draw_circle", "Draw a circle", ToolCategory.Draw2d, writes: true));
        return new ChatViewModel(_llm, tools, new FakeExecutor(() => _exec()), _store, _time);
    }

    private async Task<ChatViewModel> Ready()
    {
        _llm.Models["m1"] = ["tools"];
        var vm = Make();
        await vm.RefreshModelsAsync();
        return vm;
    }

    private static async Task Within(Task t) => await t.WaitAsync(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task Pesan_sistem_selalu_pertama_dan_hanya_satu()
    {
        var seen = new List<List<ChatMessage>>();
        _llm.Chat = (r, _) =>
        {
            seen.Add([.. r.Messages]);
            return FakeLlm.Say("ok");
        };
        var vm = await Ready();
        vm.Input = "a";
        await Within(vm.SendAsync());
        vm.Input = "b";
        await Within(vm.SendAsync());
        Assert.Equal(2, seen.Count);
        Assert.All(seen, m =>
        {
            Assert.Equal(new ChatMessage(ChatRole.System, SystemPrompt.Text), m[0]);
            Assert.Single(m, x => x.Role == ChatRole.System);
        });
    }

    [Fact]
    public async Task Refresh_memilih_model_pertama_yang_mendukung_alat()
    {
        _llm.Models["plain"] = [];
        _llm.Models["b"] = ["tools"];
        var vm = Make();
        await vm.RefreshModelsAsync();
        Assert.Equal(2, vm.Models.Count);
        Assert.Equal("b", vm.SelectedModel?.Name);
        Assert.Equal(ChatStatus.Ready, vm.Status);
        Assert.Equal(vm.Texts["StatusReady"], vm.StatusText);
    }

    [Fact]
    public async Task Refresh_memulihkan_model_tersimpan_bila_masih_ada()
    {
        _llm.Models["a"] = ["tools"];
        _llm.Models["b"] = ["tools"];
        var vm = Make(savedModel: "b");
        await vm.RefreshModelsAsync();
        Assert.Equal("b", vm.SelectedModel?.Name);
    }

    [Fact]
    public async Task Model_tersimpan_tanpa_alat_diabaikan()
    {
        _llm.Models["a"] = ["tools"];
        _llm.Models["b"] = [];
        var vm = Make(savedModel: "b");
        await vm.RefreshModelsAsync();
        Assert.Equal("a", vm.SelectedModel?.Name);
    }

    [Fact]
    public async Task Tidak_ada_model_beralat_memberi_status_NoToolModel()
    {
        _llm.Models["plain"] = [];
        var vm = Make();
        await vm.RefreshModelsAsync();
        Assert.Equal(ChatStatus.NoToolModel, vm.Status);
        Assert.Null(vm.SelectedModel);
        Assert.Equal(vm.Texts["StatusNoToolModel"], vm.StatusText);
        vm.Input = "hi";
        Assert.False(vm.SendCommand.CanExecute(null));
        await vm.SendAsync();
        Assert.Empty(vm.Messages);
        Assert.Equal(0, _llm.ChatCalls);
    }

    [Fact]
    public async Task Ollama_tidak_terjangkau_memberi_status_dan_petunjuk()
    {
        _llm.ListError = new LlmException(LlmErrorKind.Unreachable, "raw");
        var vm = Make();
        await vm.RefreshModelsAsync();
        Assert.Equal(ChatStatus.OllamaUnreachable, vm.Status);
        Assert.Contains("ollama pull qwen3:14b", vm.StatusText);
    }

    [Fact]
    public async Task Model_tanpa_alat_tidak_bisa_dipilih_dan_pilihan_disimpan()
    {
        _llm.Models["a"] = ["tools"];
        _llm.Models["b"] = ["tools"];
        _llm.Models["plain"] = [];
        var vm = Make();
        await vm.RefreshModelsAsync();
        vm.SelectedModel = vm.Models.Single(m => m.Name == "plain");
        Assert.Equal("a", vm.SelectedModel?.Name);
        vm.SelectedModel = vm.Models.Single(m => m.Name == "b");
        Assert.Equal("b", _store.Load().Model);
    }

    [Fact]
    public async Task Kirim_mengalirkan_teks_ke_satu_item_asisten()
    {
        var vm = await Ready();
        _llm.Chat = (_, _) => FakeLlm.Say("Hel", "lo");
        vm.Input = "  hi  ";
        await vm.SendAsync();
        Assert.Equal([MessageKind.User, MessageKind.Assistant], vm.Messages.Select(m => m.Kind));
        Assert.Equal(["hi", "Hello"], vm.Messages.Select(m => m.Text));
        Assert.Equal("", vm.Input);
        Assert.Equal(ChatStatus.Ready, vm.Status);
    }

    [Fact]
    public async Task Tanda_tebal_markdown_dibuang_walau_terbelah_antar_potongan()
    {
        var vm = await Ready();
        var seen = new List<string?>();
        string? Shown() => vm.Messages.FirstOrDefault(m => m.Kind == MessageKind.Assistant)?.Text;
        _llm.Chat = (_, _) => Stream();
        async IAsyncEnumerable<ChatEvent> Stream()
        {
            await Task.Yield();
            yield return new ContentDelta("Luas **200");
            _time.Advance(TimeSpan.FromMilliseconds(75));
            yield return new ContentDelta("*"); // flushed: the closing "**" is split, one "*" is shown for now
            seen.Add(Shown());
            _time.Advance(TimeSpan.FromMilliseconds(75));
            yield return new ContentDelta("* m2, layer *A*");
            seen.Add(Shown());
        }
        vm.Input = "ukur";
        await vm.SendAsync();
        Assert.Equal(["Luas 200*", "Luas 200 m2, layer *A*"], seen);
        Assert.Equal("Luas 200 m2, layer *A*", Shown());
    }

    [Fact]
    public async Task Update_streaming_dibatch_75_ms()
    {
        var vm = await Ready();
        var seen = new List<string?>();
        string? Shown() => vm.Messages.FirstOrDefault(m => m.Kind == MessageKind.Assistant)?.Text;
        _llm.Chat = (_, _) => Stream();
        async IAsyncEnumerable<ChatEvent> Stream()
        {
            await Task.Yield();
            yield return new ContentDelta("a");
            seen.Add(Shown());
            yield return new ContentDelta("b");
            seen.Add(Shown());
            _time.Advance(TimeSpan.FromMilliseconds(74));
            yield return new ContentDelta("c");
            seen.Add(Shown());
            _time.Advance(TimeSpan.FromMilliseconds(1));
            yield return new ContentDelta("d");
            seen.Add(Shown());
            yield return new ContentDelta("e");
            seen.Add(Shown());
        }
        vm.Input = "go";
        await vm.SendAsync();
        Assert.Equal([null, null, null, "abcd", "abcd"], seen);
        Assert.Equal("abcde", Shown());
    }

    [Theory]
    [InlineData(LlmErrorKind.Unreachable, "ErrorUnreachable")]
    [InlineData(LlmErrorKind.ModelNotFound, "ErrorModelNotFound")]
    [InlineData(LlmErrorKind.ServerError, "ErrorServer")]
    [InlineData(LlmErrorKind.BadResponse, "ErrorBadResponse")]
    [InlineData(LlmErrorKind.Timeout, "ErrorTimeout")]
    public async Task LlmException_dipetakan_ke_teks_resource_bukan_pesan_mentah(LlmErrorKind kind, string key)
    {
        var vm = await Ready();
        _llm.Chat = (_, _) => throw new LlmException(kind, "RAW-SECRET-DETAIL");
        vm.Input = "go";
        await vm.SendAsync();
        var last = vm.Messages[^1];
        Assert.Equal(MessageKind.Error, last.Kind);
        Assert.Equal(vm.Texts[key], last.Text);
        Assert.DoesNotContain("RAW", last.Text);
        Assert.Equal(ChatStatus.Ready, vm.Status);
    }

    [Fact]
    public async Task Exception_lain_memberi_teks_umum_tanpa_pesan_mentah()
    {
        var vm = await Ready();
        _llm.Chat = (_, _) => throw new InvalidOperationException("RAW-SECRET-DETAIL");
        vm.Input = "go";
        await vm.SendAsync();
        Assert.Equal(vm.Texts["ErrorUnexpected"], vm.Messages[^1].Text);
        Assert.Equal(ChatStatus.Ready, vm.Status);
    }

    [Fact]
    public async Task Stop_membatalkan_dan_kembali_siap()
    {
        var vm = await Ready();
        var started = new TaskCompletionSource();
        _llm.Chat = (_, ct) => Hang(ct);
        async IAsyncEnumerable<ChatEvent> Hang([EnumeratorCancellation] CancellationToken ct)
        {
            yield return new ContentDelta("partial");
            started.SetResult();
            await Task.Delay(Timeout.Infinite, ct);
        }
        vm.Input = "go";
        var run = vm.SendAsync();
        await Within(started.Task);
        Assert.Equal(ChatStatus.Busy, vm.Status);
        Assert.True(vm.StopCommand.CanExecute(null));
        vm.StopCommand.Execute(null);
        await Within(run);
        Assert.Equal(ChatStatus.Ready, vm.Status);
        Assert.Equal(MessageKind.Info, vm.Messages[^1].Kind);
        Assert.Equal(vm.Texts["StopCancelled"], vm.Messages[^1].Text);
        Assert.Equal("partial", vm.Messages.Single(m => m.Kind == MessageKind.Assistant).Text);
    }

    [Fact]
    public async Task Input_kosong_diabaikan()
    {
        var vm = await Ready();
        vm.Input = "   ";
        await vm.SendAsync();
        Assert.Empty(vm.Messages);
        Assert.Equal(0, _llm.ChatCalls);
    }

    [Fact]
    public async Task Kirim_kedua_saat_sibuk_diabaikan()
    {
        var vm = await Ready();
        var gate = new TaskCompletionSource();
        _llm.Chat = (_, _) => Wait();
        async IAsyncEnumerable<ChatEvent> Wait()
        {
            await gate.Task;
            yield return new ContentDelta("x");
        }
        vm.Input = "one";
        var first = vm.SendAsync();
        vm.Input = "two";
        await vm.SendAsync();
        Assert.Equal(1, _llm.ChatCalls);
        Assert.Single(vm.Messages);
        gate.SetResult();
        await Within(first);
        Assert.Equal(1, _llm.ChatCalls);
    }

    [Fact]
    public async Task Alat_menambah_item_info_dan_teks_setelahnya_item_baru()
    {
        var vm = await Ready();
        var round = 0;
        _llm.Chat = (_, _) => ++round == 1 ? SayThenCall("before", ValidCall) : FakeLlm.Say("done");
        vm.Input = "draw";
        await vm.SendAsync();
        Assert.Equal(
            [MessageKind.User, MessageKind.Assistant, MessageKind.Info, MessageKind.Info, MessageKind.Assistant],
            vm.Messages.Select(m => m.Kind));
        Assert.Equal("before", vm.Messages[1].Text);
        Assert.Equal(vm.Texts.Format("InfoToolStarted", "draw_circle"), vm.Messages[2].Text);
        Assert.Equal(vm.Texts.Format("InfoToolFinished", "draw_circle"), vm.Messages[3].Text);
        Assert.Equal("done", vm.Messages[4].Text);
    }

    private static async IAsyncEnumerable<ChatEvent> SayThenCall(string text, string json)
    {
        await foreach (var e in FakeLlm.Say(text))
        {
            yield return e;
        }
        await foreach (var e in FakeLlm.Call(json))
        {
            yield return e;
        }
    }

    [Fact]
    public async Task Alat_gagal_memakai_teks_gagal()
    {
        var vm = await Ready();
        _exec = () => Task.FromResult<ToolOutcome>(new ToolOutcome.Completed(ToolResult.Failure([new ToolError("$", "boom")])));
        var round = 0;
        _llm.Chat = (_, _) => ++round == 1 ? FakeLlm.Call(ValidCall) : FakeLlm.Say("done");
        vm.Input = "draw";
        await vm.SendAsync();
        Assert.Equal(vm.Texts.Format("InfoToolFailed", "draw_circle"), vm.Messages[2].Text);
    }

    [Fact]
    public async Task RetryLimit_dipetakan_ke_teks_resource()
    {
        var vm = await Ready();
        _llm.Chat = (_, _) => FakeLlm.Call(InvalidCall);
        vm.Input = "draw";
        await vm.SendAsync();
        Assert.Equal(vm.Texts["StopRetryLimit"], vm.Messages[^1].Text);
        Assert.Contains(vm.Messages, m => m.Text == vm.Texts.Format("InfoToolRejected", "draw_circle"));
    }

    [Fact]
    public async Task RoundLimit_dipetakan_ke_teks_resource()
    {
        var vm = await Ready();
        _llm.Chat = (_, _) => FakeLlm.Call(ValidCall);
        vm.Input = "draw";
        await vm.SendAsync();
        Assert.Equal(vm.Texts["StopRoundLimit"], vm.Messages[^1].Text);
    }

    [Fact]
    public async Task Pengguna_batal_di_alat_dipetakan_ke_teks_dihentikan()
    {
        var vm = await Ready();
        _exec = () => Task.FromResult<ToolOutcome>(new ToolOutcome.UserCancelled());
        _llm.Chat = (_, _) => FakeLlm.Call(ValidCall);
        vm.Input = "draw";
        await vm.SendAsync();
        Assert.Equal(vm.Texts["StopCancelled"], vm.Messages[^1].Text);
        Assert.Equal(ChatStatus.Ready, vm.Status);
    }

    [Fact]
    public async Task Ganti_bahasa_mengubah_teks_menyimpan_dan_memberi_tahu_view()
    {
        var vm = await Ready();
        var changed = new List<string?>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        var en = vm.StatusText;
        vm.Language = "id";
        Assert.NotEqual(en, vm.StatusText);
        Assert.Equal("Siap.", vm.StatusText);
        Assert.Equal("id", _store.Load().Language);
        Assert.Contains(string.Empty, changed);
        vm.Language = "fr";
        Assert.Equal("id", vm.Language);
    }
}

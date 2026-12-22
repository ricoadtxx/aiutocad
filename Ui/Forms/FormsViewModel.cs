using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;
using Aiutocad.Core.Survey;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Core.Tools.Survey;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Resources;

namespace Aiutocad.Ui.Forms;

public enum FormTask
{
    ExportPoints,
    ComputeVolume,
    MeasureArea,
    CreateTin,
}

/// <summary>
/// The Form tab: builds the same parameter records as the chat tools and runs them through the same executor.
/// Runs on the main thread: no ConfigureAwait(false), no blocking (ADR-002).
/// </summary>
public sealed class FormsViewModel : INotifyPropertyChanged, IUserConfirmation
{
    private readonly IToolExecutor _executor;
    private readonly BusyState _busy;
    private CancellationTokenSource? _cts;
    private ConfirmCardViewModel? _confirm;
    private Func<string>? _result; // a function, so the text follows a later language change
    private Func<string>? _listMessage;
    private bool _resultIsError;
    private bool _loaded;
    private bool _loadPending; // the form was shown while the chat ran: load when it finishes
    private bool _layersTruncated;
    private string? _layer;
    private string _typedLayer = "";
    private Choice<FormTask> _task;
    private Choice<string?> _pointGroupChoice;
    private Choice<PointCsvFormat> _format;
    private Choice<string?> _objectType;

    public FormsViewModel(IToolExecutor executor, BusyState busy, Texts texts)
    {
        _executor = executor;
        _busy = busy;
        Texts = texts;
        Tasks =
        [
            new(FormTask.ExportPoints, () => texts["FormTaskExport"]),
            new(FormTask.ComputeVolume, () => texts["FormTaskVolume"]),
            new(FormTask.MeasureArea, () => texts["FormTaskArea"]),
            new(FormTask.CreateTin, () => texts["FormTaskTin"]),
        ];
        _task = Tasks[0];
        PointGroupChoices = [new(null, () => texts["FormAllPoints"])];
        _pointGroupChoice = PointGroupChoices[0];
        Formats = [new(PointCsvFormat.Pnezd, () => nameof(PointCsvFormat.Pnezd).ToUpperInvariant()), new(PointCsvFormat.Penzd, () => nameof(PointCsvFormat.Penzd).ToUpperInvariant())];
        _format = Formats[0];
        ObjectTypes =
        [
            new(null, () => texts["FormAllTypes"]),
            .. new[] { "LWPOLYLINE", "POLYLINE", "CIRCLE", "ELLIPSE", "SPLINE", "HATCH", "REGION" }.Select(t => new Choice<string?>(t, () => t)),
        ];
        _objectType = ObjectTypes[0];
        RunCommand = new RelayCommand(RunAsync, () => !_busy.IsBusy);
        ReloadCommand = new RelayCommand(ReloadAsync, () => !_busy.IsBusy);
        busy.Changed += (_, _) =>
        {
            RunCommand.Raise();
            ReloadCommand.Raise();
            if (_loadPending && !_busy.IsBusy)
            {
                _loadPending = false;
                _ = ReloadAsync(); // does not throw: failures become ListMessage
            }
        };
        texts.PropertyChanged += (_, _) =>
        {
            foreach (var c in Tasks)
            {
                c.Refresh();
            }
            PointGroupChoices[0].Refresh();
            ObjectTypes[0].Refresh();
            Raise(string.Empty);
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Texts Texts { get; }

    public RelayCommand RunCommand { get; }

    public RelayCommand ReloadCommand { get; }

    public IReadOnlyList<Choice<FormTask>> Tasks { get; }

    public Choice<FormTask> SelectedTask
    {
        get => _task;
        set
        {
            if (value is null || value == _task)
            {
                return;
            }
            _task = value;
            // The last result and card belong to the previous task (a waiting card stays, it must be answered).
            if (_confirm is not { IsOpen: true })
            {
                Confirm = null;
                SetResult(null);
            }
            Raise(string.Empty);
        }
    }

    public bool IsExport => _task.Value == FormTask.ExportPoints;

    public bool IsVolume => _task.Value == FormTask.ComputeVolume;

    public bool IsArea => _task.Value == FormTask.MeasureArea;

    public bool IsTin => _task.Value == FormTask.CreateTin;

    // Lists read from the drawing.
    public IReadOnlyList<string> Layers { get; private set; } = [];

    public IReadOnlyList<string> Surfaces { get; private set; } = [];

    public IReadOnlyList<string> PointGroups { get; private set; } = [];

    public IReadOnlyList<Choice<string?>> PointGroupChoices { get; private set; }

    /// <summary>list_layers leaves names out of a very large drawing; the layer can then be typed.</summary>
    public bool LayersTruncated => _layersTruncated;

    // Fields. A combo box writes null while its list is replaced; ReloadAsync restores the choice afterwards.
    public Choice<string?> SelectedPointGroupChoice
    {
        get => _pointGroupChoice;
        set => _pointGroupChoice = value ?? PointGroupChoices[0];
    }

    public IReadOnlyList<Choice<PointCsvFormat>> Formats { get; }

    public Choice<PointCsvFormat> SelectedFormat
    {
        get => _format;
        set => _format = value ?? _format;
    }

    public string Path { get; set; } = "";

    public bool Overwrite { get; set; }

    public string? BaseSurface { get; set; }

    public string? ComparisonSurface { get; set; }

    public string VolumeName { get; set; } = "";

    // Chosen from the list or typed (truncated list only): the last input wins, so what is shown is what runs.
    public string? Layer
    {
        get => _layer;
        set
        {
            _layer = value;
            if (value is not null)
            {
                _typedLayer = "";
                Raise(nameof(TypedLayer));
            }
            Raise(nameof(Layer));
        }
    }

    public string TypedLayer
    {
        get => _typedLayer;
        set
        {
            _typedLayer = value;
            if (value.Length > 0)
            {
                _layer = null;
                Raise(nameof(Layer));
            }
        }
    }

    public IReadOnlyList<Choice<string?>> ObjectTypes { get; }

    public Choice<string?> SelectedObjectType
    {
        get => _objectType;
        set => _objectType = value ?? _objectType;
    }

    public string? TinPointGroup { get; set; }

    public string SurfaceName { get; set; } = "";

    // Output.
    public ConfirmCardViewModel? Confirm
    {
        get => _confirm;
        private set
        {
            _confirm = value;
            Raise(nameof(Confirm));
        }
    }

    public string ResultText => _result?.Invoke() ?? "";

    public bool HasResult => _result is not null;

    public bool ResultIsError => _resultIsError;

    public string ListMessage => _listMessage?.Invoke() ?? "";

    public bool HasListMessage => _listMessage is not null;

    /// <summary>Loads the lists the first time the form is shown (and again after <see cref="Reset"/>).</summary>
    public Task EnsureLoadedAsync()
    {
        if (_loaded)
        {
            return Task.CompletedTask;
        }
        _loadPending = _busy.IsBusy;
        return ReloadAsync();
    }

    public async Task ReloadAsync()
    {
        if (!_busy.TryEnter())
        {
            return;
        }
        try
        {
            await LoadListsAsync();
        }
        finally
        {
            _busy.Exit();
        }
    }

    /// <summary>Cancels a running task (palette hidden); an open card is closed.</summary>
    public void Stop() => _cts?.Cancel();

    /// <summary>The active drawing changed: nothing read from the old drawing may be used.</summary>
    public void Reset()
    {
        Stop();
        var wasLoaded = _loaded;
        _loaded = false;
        _pointGroupChoice = PointGroupChoices[0]; // before SetLists, so the old group is not carried over
        SetLists([], [], [], truncated: false);
        BaseSurface = ComparisonSurface = TinPointGroup = null;
        Layer = null;
        _listMessage = wasLoaded ? () => Texts["FormDrawingChanged"] : null;
        Confirm = null;
        SetResult(null);
        Raise(string.Empty);
    }

    public async Task RunAsync()
    {
        if (!_busy.TryEnter())
        {
            return;
        }
        try
        {
            Confirm = null;
            SetResult(null);
            var task = _task.Value; // the user may switch the task while a card waits
            var (tool, parameters) = Build();
            var errors = parameters.Validate();
            if (errors.Count > 0)
            {
                SetResult(() => string.Join("\n", errors.Select(e => Texts.Format("FormFieldError", FieldLabel(e.Path), e.Message))), error: true);
                return;
            }
            using var cts = _cts = new CancellationTokenSource();
            var outcome = await _executor.ExecuteAsync(tool, parameters, cts.Token);
            if (outcome is not ToolOutcome.Completed { Result: var result })
            {
                SetResult(() => Texts["FormCancelled"]);
            }
            else if (!result.Ok)
            {
                // Tool messages are English and partly written for the model; the lead line is localized.
                SetResult(() => Texts["FormToolRefused"] + "\n" + Errors(result), error: true);
            }
            else
            {
                var data = result.Data;
                SetResult(() => Summary(task, data));
                if (tool.Writes)
                {
                    await LoadListsAsync(); // the new surface belongs in the lists
                }
            }
        }
        catch (OperationCanceledException) when (_cts?.IsCancellationRequested == true)
        {
            SetResult(() => Texts["FormCancelled"]);
        }
        catch (Exception)
        {
            SetResult(() => Texts["ErrorUnexpected"], error: true);
        }
        finally
        {
            _cts = null;
            _busy.Exit();
        }
    }

    /// <summary>Shows the card in the form and waits for it; no lock, no timeout. Stop closes the card and throws.</summary>
    public async Task<bool> ConfirmAsync(ActionPlan plan, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var card = new ConfirmCardViewModel(plan, Texts);
        Confirm = card;
        try
        {
            return await card.Completion.WaitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            card.Stop();
            throw;
        }
    }

    private (ToolDefinition Tool, IToolParameters Parameters) Build() => _task.Value switch
    {
        FormTask.ExportPoints => (SurveyTools.ExportPointsCsv, new ExportPointsCsvParams(Path.Trim(), _format.Value, _pointGroupChoice.Value, Overwrite)),
        FormTask.ComputeVolume => (SurveyTools.ComputeVolume, new ComputeVolumeParams(BaseSurface ?? "", ComparisonSurface ?? "", VolumeName.Trim())),
        FormTask.MeasureArea => (SurveyTools.MeasureArea, new MeasureAreaParams(Layer ?? TypedLayer.Trim(), _objectType.Value)),
        _ => (SurveyTools.CreateTinSurface, new CreateTinSurfaceParams(SurfaceName.Trim(), TinPointGroup ?? "")),
    };

    private string FieldLabel(string path) => path switch
    {
        "$.path" => Texts["FormPath"],
        "$.format" => Texts["FormFormat"],
        "$.point_group" => Texts["FormPointGroup"],
        "$.base_surface" => Texts["FormBaseSurface"],
        "$.comparison_surface" => Texts["FormComparisonSurface"],
        "$.layer" => Texts["FormLayer"],
        "$.object_type" => Texts["FormObjectType"],
        "$.name" => Texts[IsVolume ? "FormVolumeName" : "FormSurfaceName"],
        _ => path,
    };

    private static string Errors(ToolResult result) => string.Join("\n", result.Errors.Select(e => e.Message));

    private async Task LoadListsAsync()
    {
        try
        {
            var layers = await Query(QueryTools.ListLayers);
            var civil = await Query(QueryTools.ListCivilObjects);

            List<string> layerNames = [];
            var truncated = false;
            if (layers is { Ok: true, Data: { } l })
            {
                layerNames.AddRange(Names(l["layers"]));
                foreach (var (_, names) in l["default_layers_by_color"]?.AsObject() ?? [])
                {
                    layerNames.AddRange(names!.AsArray().Select(n => n!.GetValue<string>()));
                }
                layerNames.Sort(StringComparer.OrdinalIgnoreCase);
                truncated = l["truncated"]?.GetValue<bool>() ?? false;
            }
            var ok = civil is { Ok: true, Data: not null };
            SetLists(
                layerNames,
                ok ? [.. Names(civil!.Data!["surfaces"])] : [],
                ok ? [.. Names(civil!.Data!["point_groups"])] : [],
                truncated);

            var messages = new[] { layers, civil }.Where(r => r is { Ok: false }).Select(r => Errors(r!)).Distinct().ToList();
            var civilTruncated = ok && (civil!.Data!["truncated"]?.GetValue<bool>() ?? false);
            _listMessage = messages.Count == 0 && !civilTruncated
                ? null
                : () => string.Join("\n", civilTruncated ? [.. messages, Texts.Format("FormCivilTruncated", QueryShaping.MaxItems)] : messages);
            _loaded = true;
        }
        catch (Exception)
        {
            _listMessage = () => Texts["ErrorUnexpected"];
        }
        Raise(nameof(ListMessage));
        Raise(nameof(HasListMessage));
    }

    private async Task<ToolResult?> Query(ToolDefinition tool) =>
        await _executor.ExecuteAsync(tool, new NoParams(), CancellationToken.None) is ToolOutcome.Completed c ? c.Result : null;

    private static IEnumerable<string> Names(JsonNode? array) =>
        array?.AsArray().Select(i => i!["name"]!.GetValue<string>()) ?? [];

    // Replaces the lists, then restores every choice that still exists; a vanished one is cleared, never substituted.
    private void SetLists(IReadOnlyList<string> layers, IReadOnlyList<string> surfaces, IReadOnlyList<string> groups, bool truncated)
    {
        var (layer, baseSurface, comparison, tinGroup, group) = (Layer, BaseSurface, ComparisonSurface, TinPointGroup, _pointGroupChoice.Value);
        var all = PointGroupChoices[0];

        Layers = layers;
        Surfaces = surfaces;
        PointGroups = groups;
        // A vanished group stays listed and selected (the tool rejects it): falling back to "all points" would export something else.
        IReadOnlyList<string> names = group is null || groups.Contains(group) ? groups : [.. groups, group];
        PointGroupChoices = [all, .. names.Select(g => new Choice<string?>(g, () => g))];
        _layersTruncated = truncated;
        Raise(nameof(Layers));
        Raise(nameof(Surfaces));
        Raise(nameof(PointGroups));
        Raise(nameof(PointGroupChoices));
        Raise(nameof(LayersTruncated));

        Layer = layer is not null && layers.Contains(layer) ? layer : null;
        if (!truncated)
        {
            _typedLayer = ""; // its box is hidden, so it must not be used
            Raise(nameof(TypedLayer));
        }
        BaseSurface = baseSurface is not null && surfaces.Contains(baseSurface) ? baseSurface : null;
        ComparisonSurface = comparison is not null && surfaces.Contains(comparison) ? comparison : null;
        TinPointGroup = tinGroup is not null && groups.Contains(tinGroup) ? tinGroup : null;
        _pointGroupChoice = PointGroupChoices.First(c => c.Value == group);
        Raise(nameof(Layer));
        Raise(nameof(BaseSurface));
        Raise(nameof(ComparisonSurface));
        Raise(nameof(TinPointGroup));
        Raise(nameof(SelectedPointGroupChoice));
    }

    private void SetResult(Func<string>? text, bool error = false)
    {
        _result = text;
        _resultIsError = error;
        Raise(nameof(ResultText));
        Raise(nameof(HasResult));
        Raise(nameof(ResultIsError));
    }

    private string Summary(FormTask task, JsonNode? data)
    {
        var lines = new List<string>();
        var length = data?["units"]?.GetValue<string>();
        var area = data?["area_units"]?.GetValue<string>();
        var volume = data?["volume_units"]?.GetValue<string>();
        string Text(string key) => data?[key]?.GetValue<string>() ?? "-";
        // Values are shown as the tool returned them; a unit is added only when the tool knows it.
        string Value(string key, string? unit = null) => data?[key] is not { } n
            ? "-"
            : double.Parse(n.ToJsonString(), CultureInfo.InvariantCulture).ToString("#,0.####", Texts.Culture) + (unit is null ? "" : " " + unit);

        switch (task)
        {
            case FormTask.ExportPoints:
                lines.Add(Texts.Format("FormResultExport", Value("point_count"), Text("path")));
                break;
            case FormTask.MeasureArea:
                lines.Add(Texts.Format("FormResultArea", Text("layer"), Value("object_count"), Value("total_area", area), Value("total_perimeter", length)));
                if (Value("object_count") == "0")
                {
                    lines.Add(Texts["FormResultAreaNone"]);
                }
                lines.Add(Texts.Format("FormResultSkipped", Value("skipped_open"), Value("skipped_error")));
                break;
            case FormTask.ComputeVolume:
                lines.Add(Texts.Format("FormResultVolume", Text("name"), Value("cut_volume", volume), Value("fill_volume", volume), Value("net_volume", volume)));
                break;
            default:
                lines.Add(Texts.Format("FormResultSurface", Text("name"), Value("point_count"), Value("triangle_count")));
                lines.Add(Texts.Format("FormResultElevation", Value("min_elevation", length), Value("max_elevation", length), Value("mean_elevation", length)));
                lines.Add(Texts.Format("FormResultSurfaceArea", Value("area_2d", area), Value("area_3d", area)));
                if (data?["out_of_date"]?.GetValue<bool>() == true)
                {
                    lines.Add(Texts["FormResultOutOfDate"]);
                }
                break;
        }
        if (length is null)
        {
            lines.Add(Texts["FormUnitsUnknown"]);
            if (data?["units_note"]?.GetValue<string>() is { } note)
            {
                lines.Add(note);
            }
        }
        return string.Join("\n", lines);
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

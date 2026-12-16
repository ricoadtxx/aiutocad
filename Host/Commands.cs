using System.Globalization;
using System.Net.Http;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Host;
using Aiutocad.Llm;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Resources;
using Aiutocad.Ui.Settings;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Windows;

[assembly: CommandClass(typeof(Commands))]

namespace Aiutocad.Host;

public sealed class Commands
{
    // Fixed id so AutoCAD restores the dock position across sessions.
    private static readonly Guid PaletteId = new("19467305-d893-42de-bae0-f10b49c393f6");
    private static PaletteSet? _palette;
    private static ChatViewModel? _vm;
    private static Document? _active;

    [CommandMethod("AIUTOCAD")]
    public static void Open()
    {
        try
        {
            if (_palette is null)
            {
                Create();
            }
            _palette!.Visible = true;
        }
        catch (System.Exception)
        {
            var texts = _vm?.Texts ?? new Texts(CultureInfo.CurrentUICulture);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n" + texts["ErrorUnexpected"] + "\n");
        }
    }

    private static void Create()
    {
        // shortcut: 10 min covers a cold model load (227 s seen in spike); revisit after benchmark.
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        var llm = new OllamaProvider(http, new OllamaOptions(OllamaDefaults.NumCtx, OllamaDefaults.KeepAlive));
        var tools = new ToolRegistry();
        tools.Add(AskUserTool.Definition);
        foreach (var t in QueryTools.All)
        {
            tools.Add(t);
        }
        var vm = new ChatViewModel(llm, tools, new HostToolExecutor(), new SettingsStore(SettingsStore.DefaultPath), TimeProvider.System);
        var palette = new PaletteSet(vm.Texts["PanelTitle"], PaletteId)
        {
            MinimumSize = new System.Drawing.Size(360, 500),
            // Initial size before the first show; AutoCAD is expected to restore a saved size (checklist step 26).
            Size = new System.Drawing.Size(440, 680),
        };
        var view = new ChatView { DataContext = vm, Theme = ReadTheme() };
        palette.AddVisual(vm.Texts["PanelTitle"], view);
        palette.StateChanged += (_, e) =>
        {
            if (e.NewState == StateEventIndex.Hide)
            {
                StopTurn();
            }
        };
        // Stop only on a real switch: the event may also fire when AutoCAD regains focus (unverified).
        _active = Application.DocumentManager.MdiActiveDocument;
        Application.DocumentManager.DocumentActivated += (_, e) =>
        {
            if (e.Document != _active)
            {
                _active = e.Document;
                StopTurn();
            }
        };
        // Subscribed last, so a failed Create() (retried on the next Open) never leaves a handler behind.
        Application.SystemVariableChanged += (_, e) =>
        {
            if (string.Equals(e.Name, "COLORTHEME", StringComparison.OrdinalIgnoreCase))
            {
                // Dispatcher: the event thread is not documented; an exception must never reach AutoCAD.
                view.Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        view.Theme = ReadTheme();
                    }
                    catch (System.Exception)
                    {
                    }
                });
            }
        };
        _vm = vm;
        _palette = palette;
        _ = vm.RefreshModelsAsync();
    }

    // COLORTHEME: 0 = dark, 1 = light. Anything else or a failed read falls back to light, silently.
    private static UiTheme ReadTheme()
    {
        try
        {
            return Application.GetSystemVariable("COLORTHEME") switch
            {
                short s when s == 0 => UiTheme.Dark,
                int i when i == 0 => UiTheme.Dark,
                _ => UiTheme.Light,
            };
        }
        catch (System.Exception)
        {
            return UiTheme.Light;
        }
    }

    private static void StopTurn()
    {
        if (_vm is { StopCommand: var stop } && stop.CanExecute(null))
        {
            stop.Execute(null);
        }
    }
}

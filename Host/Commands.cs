using System.Globalization;
using System.Net.Http;
using Aiutocad.Core.AskUser;
using Aiutocad.Core.Tools;
using Aiutocad.Core.Tools.Draw;
using Aiutocad.Core.Tools.Query;
using Aiutocad.Core.Tools.Survey;
using Aiutocad.Host;
using Aiutocad.Llm;
using Aiutocad.Ui;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Forms;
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
    private static FormsViewModel? _forms;
    private static Document? _active;
    private static bool _sizeChecked;
    private static readonly System.Drawing.Size InitialSize = new(440, 680);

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
            if (!_sizeChecked)
            {
                // Once per session, after the first successful show (a failed show retries).
                EnsureMinimumSize(_palette);
                _sizeChecked = true;
            }
        }
        catch (System.Exception)
        {
            var texts = _vm?.Texts ?? new Texts(CultureInfo.CurrentUICulture);
            Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage("\n" + texts["ErrorUnexpected"] + "\n");
        }
    }

    // AutoCAD runs a palette's restore command at startup when the palette was open at shutdown
    // (Profile.aws StartupInfo). Without one it typed the title ("Asisten AIUTOCAD" = Asisten, AIUTOCAD)
    // and the panel opened even on the Start tab. This command does nothing: the user opens the panel.
    private const string RestoreCommand = "AIUTOCAD_STARTUP";

    [CommandMethod(RestoreCommand, CommandFlags.Session | CommandFlags.NoHistory)]
    public static void StartupRestore()
    {
    }

    private static void Create()
    {
        // shortcut: 10 min covers a cold model load (227 s seen in spike); revisit after benchmark.
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        var llm = new OllamaProvider(http, new OllamaOptions(OllamaDefaults.NumCtx, OllamaDefaults.KeepAlive));
        var tools = new ToolRegistry();
        tools.Add(AskUserTool.Definition);
        foreach (var t in QueryTools.All.Concat(SurveyTools.All).Concat(DrawTools.All))
        {
            tools.Add(t);
        }
        var executor = new HostToolExecutor();
        var busy = new BusyState();
        var vm = new ChatViewModel(llm, tools, executor, new SettingsStore(SettingsStore.DefaultPath), TimeProvider.System, busy, new PointPicker());
        executor.Confirmation = vm;
        // The form has its own executor so its confirmation card appears in the Form tab.
        var formExecutor = new HostToolExecutor();
        var forms = new FormsViewModel(formExecutor, busy, vm.Texts);
        formExecutor.Confirmation = forms;
        var palette = new PaletteSet(vm.Texts["PanelTitle"], RestoreCommand, PaletteId)
        {
            MinimumSize = new System.Drawing.Size(360, 500),
            Size = InitialSize,
        };
        var view = new ChatView { DataContext = vm, Forms = forms, Theme = ReadTheme() };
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
                forms.Reset();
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
        _forms = forms;
        _palette = palette;
        _ = vm.RefreshModelsAsync();
    }

    // AutoCAD restores a saved size on first show and ignores MinimumSize for it (seen with a 300x400 size
    // saved by v0.1.0). A floating palette below the minimum gets the initial size; a docked one is left alone.
    private static void EnsureMinimumSize(PaletteSet palette)
    {
        if (palette.Dock == DockSides.None
            && (palette.Size.Width < palette.MinimumSize.Width || palette.Size.Height < palette.MinimumSize.Height))
        {
            palette.Size = InitialSize;
        }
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
        _forms?.Stop();
    }
}

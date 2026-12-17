using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using Aiutocad.Core.Tools;
using Aiutocad.Ui.Chat;
using Aiutocad.Ui.Settings;

namespace Aiutocad.Ui.Tests;

public class ThemeTests
{
    private static readonly string Root = FindRoot();
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AIUTOCAD.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("AIUTOCAD.slnx not found.");
    }

    private static XDocument Theme(string name) => XDocument.Load(Path.Combine(Root, "Ui", "Themes", name + ".xaml"));

    private static List<string> Keys(string name) =>
        Theme(name).Root!.Elements().Select(e => (string)e.Attribute(X + "Key")!).Order().ToList();

    private static Color Hex(string theme, string key)
    {
        var value = (string)Theme(theme).Root!.Elements().Single(e => (string?)e.Attribute(X + "Key") == key).Attribute("Color")!;
        return (Color)ColorConverter.ConvertFromString(value);
    }

    private static double Luminance(Color c)
    {
        static double Lin(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return (0.2126 * Lin(c.R)) + (0.7152 * Lin(c.G)) + (0.0722 * Lin(c.B));
    }

    private static double Contrast(Color a, Color b)
    {
        var (hi, lo) = (Luminance(a), Luminance(b));
        if (hi < lo)
        {
            (hi, lo) = (lo, hi);
        }
        return (hi + 0.05) / (lo + 0.05);
    }

    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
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

    private static ChatView NewView()
    {
        var path = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json");
        var vm = new ChatViewModel(new FakeLlm(), new ToolRegistry(), new FakeExecutor(FakeExecutor.Ok), new SettingsStore(path), TimeProvider.System);
        return new ChatView { DataContext = vm };
    }

    private static Color Resolve(FrameworkElement e, string key) => ((SolidColorBrush)e.FindResource(key)).Color;

    [Fact]
    public void Tiga_kamus_tema_punya_set_kunci_sama()
    {
        var light = Keys("Light");
        Assert.NotEmpty(light);
        Assert.Equal(light, Keys("Dark"));
        Assert.Equal(light, Keys("HighContrast"));
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Pasangan_teks_dan_latar_memenuhi_kontras_45(string theme)
    {
        (string Fg, string Bg)[] pairs =
        [
            ("Aiu.Foreground", "Aiu.PanelBackground"),
            ("Aiu.MutedForeground", "Aiu.PanelBackground"),
            ("Aiu.ErrorForeground", "Aiu.PanelBackground"),
            ("Aiu.Accent", "Aiu.PanelBackground"),
            ("Aiu.Foreground", "Aiu.InputBackground"),
            ("Aiu.MutedForeground", "Aiu.InputBackground"),
            ("Aiu.Foreground", "Aiu.ControlBackground"),
            ("Aiu.MutedForeground", "Aiu.ControlBackground"),
            ("Aiu.Foreground", "Aiu.ControlHoverBackground"),
            ("Aiu.AccentForeground", "Aiu.Accent"),
            ("Aiu.Foreground", "Aiu.AssistantBubble"),
            ("Aiu.MutedForeground", "Aiu.AssistantBubble"),
            ("Aiu.AssistantLabel", "Aiu.AssistantBubble"),
            ("Aiu.AssistantLabel", "Aiu.PanelBackground"),
            ("Aiu.Foreground", "Aiu.UserBubble"),
            ("Aiu.MutedForeground", "Aiu.UserBubble"),
        ];
        foreach (var (fg, bg) in pairs)
        {
            var ratio = Contrast(Hex(theme, fg), Hex(theme, bg));
            Assert.True(ratio >= 4.5, $"{theme}: {fg} di atas {bg} = {ratio:F2}");
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Garis_dan_aksen_memenuhi_kontras_bukan_teks_3(string theme)
    {
        foreach (var fg in new[] { "Aiu.Border", "Aiu.Accent" })
        {
            foreach (var bg in new[] { "Aiu.PanelBackground", "Aiu.InputBackground" })
            {
                var ratio = Contrast(Hex(theme, fg), Hex(theme, bg));
                Assert.True(ratio >= 3.0, $"{theme}: {fg} di atas {bg} = {ratio:F2}");
            }
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Garis_aksen_gelembung_dan_thumb_scrollbar_memenuhi_kontras_3(string theme)
    {
        (string Fg, string Bg)[] pairs =
        [
            ("Aiu.Accent", "Aiu.AssistantBubble"),
            ("Aiu.Border", "Aiu.PanelBackground"), // thumb di atas jalur
            ("Aiu.MutedForeground", "Aiu.PanelBackground"), // thumb saat hover
        ];
        foreach (var (fg, bg) in pairs)
        {
            var ratio = Contrast(Hex(theme, fg), Hex(theme, bg));
            Assert.True(ratio >= 3.0, $"{theme}: {fg} di atas {bg} = {ratio:F2}");
        }
    }

    [Fact]
    public void Gelembung_pesan_rata_kiri_kanan_maks_90_persen_dan_label_AIUTOCAD()
    {
        Sta(() =>
        {
            var view = NewView();
            var vm = (ChatViewModel)view.DataContext;
            vm.Messages.Add(new ChatItem(MessageKind.User, "halo dari pengguna", null));
            vm.Messages.Add(new ChatItem(MessageKind.Assistant, "jawaban " + new string('x', 400), null));
            vm.Messages.Add(new ChatItem(MessageKind.Error, "pesan error", null));
            vm.Messages.Add(new ChatItem(MessageKind.Info, "pesan info", null));
            view.Measure(new Size(440, 680));
            view.Arrange(new Rect(0, 0, 440, 680));
            view.UpdateLayout();

            var bubbles = Visual<Border>(view).Where(b => b.Child is StackPanel && b.DataContext is ChatItem).ToList();
            Assert.Equal(4, bubbles.Count);
            var (user, assistant, error, info) = (bubbles[0], bubbles[1], bubbles[2], bubbles[3]);

            double ItemWidth(Border b) => ((Grid)b.Parent).ActualWidth;
            foreach (var b in new[] { user, assistant })
            {
                Assert.True(b.ActualWidth <= (ItemWidth(b) * 0.91) + 0.5, $"{b.ActualWidth} > 91% dari {ItemWidth(b)}");
            }
            Assert.True(assistant.ActualWidth > ItemWidth(assistant) * 0.8, "teks panjang harus memenuhi ~90%");

            var (ug, ag) = ((Grid)user.Parent, (Grid)assistant.Parent);
            var uRight = user.TranslatePoint(new Point(user.ActualWidth, 0), ug).X;
            var aLeft = assistant.TranslatePoint(new Point(0, 0), ag).X;
            Assert.True(Math.Abs(uRight - ug.ActualWidth) < 1.0, $"pengguna harus rata kanan: {uRight} vs {ug.ActualWidth}");
            Assert.True(Math.Abs(aLeft) < 1.0, $"asisten harus rata kiri: {aLeft}");
            Assert.Equal(Hex("Light", "Aiu.UserBubble"), ((SolidColorBrush)user.Background).Color);
            Assert.Equal(Hex("Light", "Aiu.AssistantBubble"), ((SolidColorBrush)assistant.Background).Color);
            Assert.Equal(Hex("Light", "Aiu.Accent"), ((SolidColorBrush)assistant.BorderBrush).Color);
            Assert.Equal(new Thickness(3, 0, 0, 0), assistant.BorderThickness);
            Assert.Equal(new CornerRadius(6), assistant.CornerRadius);

            var texts = Visual<TextBox>(view).Where(t => t.DataContext is ChatItem).ToList();
            Assert.Equal(4, texts.Count);
            Assert.All(texts, t =>
            {
                Assert.True(t.IsReadOnly);
                Assert.Equal(14.0, t.FontSize);
            });
            Assert.Equal("pesan error", texts[2].Text);
            Assert.Equal("pesan info", texts[3].Text);
            Assert.True(error.ActualWidth > 0 && info.ActualWidth > 0);

            var label = Visual<TextBlock>(assistant).First(t => t.Text == "AIUTOCAD");
            Assert.Equal(FontWeights.Bold, label.FontWeight);
            Assert.Equal(13.0, label.FontSize);
            Assert.Equal(Hex("Light", "Aiu.AssistantLabel"), ((SolidColorBrush)label.Foreground).Color);
            var userLabel = Visual<TextBlock>(user).First(t => t.Text == "Anda" || t.Text == "You");
            Assert.Equal(Hex("Light", "Aiu.MutedForeground"), ((SolidColorBrush)userLabel.Foreground).Color);
            Assert.Equal(13.0, userLabel.FontSize);
            Assert.DoesNotContain(Visual<TextBlock>(error), t => t.Visibility == Visibility.Visible && t.Text.Length > 0 && t.Text is "AIUTOCAD" or "Anda" or "You");

            view.Theme = UiTheme.Dark;
            view.UpdateLayout();
            Assert.Equal(Hex("Dark", "Aiu.AssistantLabel"), ((SolidColorBrush)label.Foreground).Color);
            Assert.Equal(Hex("Dark", "Aiu.UserBubble"), ((SolidColorBrush)user.Background).Color);
        });
    }

    [Fact]
    public void Scrollbar_bertema_dan_kotak_input_3_sampai_10_baris()
    {
        Sta(() =>
        {
            var view = NewView();
            var vm = (ChatViewModel)view.DataContext;
            for (var i = 0; i < 40; i++)
            {
                vm.Messages.Add(new ChatItem(MessageKind.Info, "baris " + i, null));
            }
            view.Measure(new Size(440, 400));
            view.Arrange(new Rect(0, 0, 440, 400));
            view.UpdateLayout();

            var bar = Visual<System.Windows.Controls.Primitives.ScrollBar>(view)
                .First(s => s.Orientation == Orientation.Vertical && s.Visibility == Visibility.Visible);
            Assert.Equal(12.0, bar.Width);
            Assert.NotEmpty(Visual<System.Windows.Controls.Primitives.Thumb>(bar));

            var input = Visual<TextBox>(view).First(t => t.AcceptsReturn);
            Assert.Equal(3, input.MinLines);
            Assert.Equal(10, input.MaxLines);
        });
    }

    // A restored palette can be narrower than any minimum we set: the content must reflow, not clip.
    [Theory]
    [InlineData(260)]
    [InlineData(300)]
    [InlineData(440)]
    public void Panel_sempit_tidak_memotong_tombol(double width)
    {
        Sta(() =>
        {
            var view = NewView();
            view.Measure(new Size(width, 500));
            view.Arrange(new Rect(0, 0, width, 500));
            view.UpdateLayout();

            Assert.True(view.ActualWidth <= width + 0.5, $"view {view.ActualWidth} > {width}");
            var buttons = Visual<Control>(view).Where(c => c is Button or ComboBox && c.Visibility == Visibility.Visible && c.ActualWidth > 0).ToList();
            Assert.NotEmpty(buttons);
            foreach (var b in buttons)
            {
                var right = b.TransformToAncestor(view).Transform(new Point(b.ActualWidth, 0)).X;
                Assert.True(right <= width + 0.5, $"{b.GetType().Name} right edge {right} > {width}");
                // A star column can squeeze a control below its desired size, clipping it inside its own bounds.
                var desired = b.DesiredSize.Width - b.Margin.Left - b.Margin.Right; // DesiredSize includes the margin
                Assert.True(b.ActualWidth + 0.5 >= desired, $"{b.GetType().Name} squeezed {b.ActualWidth} < {desired}");
            }
        });
    }

    private static readonly string[] ColorProps = ["Foreground", "Background", "Fill", "Stroke", "Color", "OpacityMask"];
    private static readonly Regex AllowedColor = new(@"^(\{DynamicResource Aiu\.[\w.]+\}|Transparent|\{TemplateBinding \w+\})$");

    private static bool IsColorProp(string name)
    {
        var n = name[(name.LastIndexOf('.') + 1)..];
        return ColorProps.Contains(n) || n.EndsWith("Brush", StringComparison.Ordinal);
    }

    private static IEnumerable<string> UiXaml(bool includeThemes) =>
        Directory.EnumerateFiles(Path.Combine(Root, "Ui"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                && (includeThemes || !new[] { "Light.xaml", "Dark.xaml", "HighContrast.xaml" }.Contains(Path.GetFileName(f))));

    [Fact]
    public void Xaml_tidak_berisi_warna_tertulis_langsung()
    {
        var bad = new List<string>();
        var known = Keys("Light").ToHashSet();
        foreach (var file in UiXaml(false))
        {
            var name = Path.GetFileName(file);
            foreach (var e in XDocument.Load(file).Descendants())
            {
                if (e.Name.LocalName.EndsWith("Brush", StringComparison.Ordinal) && !e.Name.LocalName.Contains('.'))
                {
                    bad.Add($"{name} elemen <{e.Name.LocalName}>");
                }
                foreach (var a in e.Attributes().Where(a => IsColorProp(a.Name.LocalName)))
                {
                    Check(name, a.Name.LocalName, a.Value);
                }
                if (e.Name.LocalName == "Setter" && e.Attribute("Property") is { } p && IsColorProp(p.Value) && e.Attribute("Value") is { } v)
                {
                    Check(name, p.Value, v.Value);
                }
            }
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\bAiu\.[\w.]+"))
            {
                if (!known.Contains(m.Value))
                {
                    bad.Add($"{name} kunci tidak ada: {m.Value}");
                }
            }
        }
        Assert.True(bad.Count == 0, "Warna tertulis langsung: " + string.Join("; ", bad));

        void Check(string file, string prop, string value)
        {
            if (!AllowedColor.IsMatch(value))
            {
                bad.Add($"{file} {prop}={value}");
            }
        }
    }

    [Fact]
    public void Kode_ui_tidak_memakai_Brushes()
    {
        var hits = Directory.EnumerateFiles(Path.Combine(Root, "Ui"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"\bBrushes\."))
            .ToList();
        Assert.True(hits.Count == 0, "Brushes. dipakai di: " + string.Join(", ", hits));
    }

    [Fact]
    public void Ganti_tema_mengubah_warna_dan_tidak_menumpuk_kamus()
    {
        Sta(() =>
        {
            var view = NewView();
            view.Measure(new Size(400, 600));
            view.Arrange(new Rect(0, 0, 400, 600));
            view.UpdateLayout();
            var count = view.Resources.MergedDictionaries.Count;

            Assert.Equal(UiTheme.Light, view.Theme);
            Assert.Equal(Hex("Light", "Aiu.PanelBackground"), Resolve(view, "Aiu.PanelBackground"));
            Assert.Equal(Hex("Light", "Aiu.PanelBackground"), ((SolidColorBrush)view.Background).Color);

            for (var i = 0; i < 3; i++)
            {
                view.Theme = UiTheme.Dark;
                view.UpdateLayout();
                Assert.Equal(Hex("Dark", "Aiu.PanelBackground"), Resolve(view, "Aiu.PanelBackground"));
                Assert.Equal(Hex("Dark", "Aiu.PanelBackground"), ((SolidColorBrush)view.Background).Color);
                Assert.Equal(Hex("Dark", "Aiu.Foreground"), ((SolidColorBrush)view.Foreground).Color);

                view.Theme = UiTheme.Light;
                view.UpdateLayout();
                Assert.Equal(Hex("Light", "Aiu.PanelBackground"), ((SolidColorBrush)view.Background).Color);
                Assert.Equal(count, view.Resources.MergedDictionaries.Count);
            }
        });
    }

    [Fact]
    public void Kamus_kontras_tinggi_termuat_dan_semua_kunci_menjadi_warna_sistem()
    {
        Sta(() =>
        {
            var host = new Grid();
            host.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/Aiutocad.Ui;component/Themes/HighContrast.xaml", UriKind.Relative),
            });
            foreach (var key in Keys("HighContrast"))
            {
                Assert.IsType<SolidColorBrush>(host.FindResource(key));
            }
            Assert.Equal(SystemColors.WindowColor, Resolve(host, "Aiu.PanelBackground"));
            Assert.Equal(SystemColors.WindowTextColor, Resolve(host, "Aiu.Foreground"));
            Assert.Equal(SystemColors.HighlightColor, Resolve(host, "Aiu.Accent"));
        });
    }

    [Fact]
    public void Gaya_implisit_tidak_bocor_ke_resource_aplikasi()
    {
        Sta(() =>
        {
            var view = NewView();
            view.Theme = UiTheme.Dark;
            Assert.True(Application.Current is null || !Application.Current.Resources.Contains(typeof(Button)));
            Assert.IsType<Style>(view.FindResource(typeof(Button)));
        });
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Kartu_tombol_utama_dan_status_memenuhi_kontras(string theme)
    {
        (string Fg, string Bg, double Min)[] pairs =
        [
            ("Aiu.Foreground", "Aiu.CardBackground", 4.5),
            ("Aiu.MutedForeground", "Aiu.CardBackground", 4.5),
            ("Aiu.ErrorForeground", "Aiu.CardBackground", 4.5),
            ("Aiu.AccentForeground", "Aiu.Accent", 4.5),
            ("Aiu.AccentForeground", "Aiu.AssistantLabel", 4.5), // tombol utama hover/ditekan
            ("Aiu.Foreground", "Aiu.ControlBackground", 4.5), // tombol utama fokus: garis Foreground
            ("Aiu.MutedForeground", "Aiu.ControlBackground", 3.0), // tombol utama nonaktif (dikecualikan WCAG, tetap terbaca)
            ("Aiu.Border", "Aiu.CardBackground", 3.0), // bingkai kartu dan garis radio/centang
            ("Aiu.Border", "Aiu.PanelBackground", 3.0),
            ("Aiu.Accent", "Aiu.CardBackground", 3.0), // fokus radio/centang
            ("Aiu.Accent", "Aiu.InputBackground", 3.0), // tanda centang / titik radio
            ("Aiu.MutedForeground", "Aiu.ControlBackground", 3.0), // tanda radio/centang nonaktif
            ("Aiu.StatusOk", "Aiu.PanelBackground", 3.0),
            ("Aiu.StatusBusy", "Aiu.PanelBackground", 3.0),
            ("Aiu.ErrorForeground", "Aiu.PanelBackground", 3.0),
        ];
        foreach (var (fg, bg, min) in pairs)
        {
            var ratio = Contrast(Hex(theme, fg), Hex(theme, bg));
            Assert.True(ratio >= min, $"{theme}: {fg} di atas {bg} = {ratio:F2} (min {min})");
        }
    }

    // Never yields: a send stays Busy and nothing touches the UI collections from another thread.
    private static async IAsyncEnumerable<Aiutocad.Llm.ChatEvent> Hang([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        yield break;
    }

    private static (ChatView View, ChatViewModel Vm) ViewWithModel()
    {
        var path = Path.Combine(Path.GetTempPath(), "aiutocad-test-" + Guid.NewGuid().ToString("N"), "s.json");
        var llm = new FakeLlm { Models = { ["m1"] = ["tools"] }, Chat = (_, ct) => Hang(ct) };
        var vm = new ChatViewModel(llm, new ToolRegistry(), new FakeExecutor(FakeExecutor.Ok), new SettingsStore(path), TimeProvider.System);
        vm.RefreshModelsAsync().GetAwaiter().GetResult(); // STA thread has no sync context: continues inline here
        var view = new ChatView { DataContext = vm };
        return (view, vm);
    }

    private static void Layout(ChatView view)
    {
        view.Measure(new Size(400, 600));
        view.Arrange(new Rect(0, 0, 400, 600));
        view.UpdateLayout();
    }

    [Fact]
    public void Kirim_tampil_saat_siap_Stop_tampil_saat_sibuk_dan_titik_status_mengikuti()
    {
        Sta(() =>
        {
            var (view, vm) = ViewWithModel();
            Layout(view);
            Button Find(System.Windows.Input.ICommand c) => Visual<Button>(view).First(b => b.Command == c);
            Assert.Equal(ChatStatus.Ready, vm.Status);
            Assert.Equal(Visibility.Visible, Find(vm.SendCommand).Visibility);
            Assert.Equal(Visibility.Collapsed, Find(vm.StopCommand).Visibility);
            var dot = Visual<System.Windows.Shapes.Ellipse>(view).Single();
            Assert.Equal(Hex("Light", "Aiu.StatusOk"), ((SolidColorBrush)dot.Fill).Color);

            // Busy: the fake stream never yields, so SendAsync parks after setting Status (no VM changes needed).
            vm.Input = "go";
            _ = vm.SendAsync();
            Assert.Equal(ChatStatus.Busy, vm.Status);
            view.UpdateLayout();
            Assert.Equal(Visibility.Collapsed, Find(vm.SendCommand).Visibility);
            Assert.Equal(Visibility.Visible, Find(vm.StopCommand).Visibility);
            Assert.Equal(Hex("Light", "Aiu.StatusBusy"), ((SolidColorBrush)dot.Fill).Color);
            view.Theme = UiTheme.Dark;
            view.UpdateLayout();
            Assert.Equal(Hex("Dark", "Aiu.StatusBusy"), ((SolidColorBrush)dot.Fill).Color);
        });
    }

    [Fact]
    public void Tombol_muat_ulang_hanya_ikon_dengan_tooltip_dan_nama()
    {
        Sta(() =>
        {
            var (view, vm) = ViewWithModel();
            Layout(view);
            var refresh = Visual<Button>(view).First(b => b.Command == vm.RefreshCommand);
            Assert.Equal(28, refresh.ActualWidth);
            Assert.Equal(vm.Texts["ButtonRefresh"], refresh.ToolTip);
            Assert.Equal(vm.Texts["ButtonRefresh"], System.Windows.Automation.AutomationProperties.GetName(refresh));
            Assert.Equal("Segoe MDL2 Assets", ((TextBlock)refresh.Content).FontFamily.Source);
        });
    }

    private static AskUserCardViewModel NewCard(Aiutocad.Core.AskUser.Question q) =>
        new(new Aiutocad.Core.AskUser.AskUserParams([q]), new Aiutocad.Ui.Resources.Texts(CultureInfo.GetCultureInfo("en")));

    [Fact]
    public void Kartu_pilihan_memakai_radio_dan_centang_bertema_dan_kartu_selesai_punya_ikon()
    {
        Sta(() =>
        {
            var (view, vm) = ViewWithModel();
            var radioCard = NewCard(new Aiutocad.Core.AskUser.Question("a", "Pilih?", Aiutocad.Core.AskUser.QuestionType.Choice, Options: ["x", "y"]));
            var checkCard = NewCard(new Aiutocad.Core.AskUser.Question("b", "Banyak?", Aiutocad.Core.AskUser.QuestionType.MultiChoice, Options: ["p", "q"]));
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", radioCard));
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", checkCard));
            Layout(view);

            var radio = Visual<RadioButton>(view).First(r => r.DataContext is AskOption);
            Assert.NotNull(radio.Template.FindName("Dot", radio));
            var outer = (System.Windows.Shapes.Ellipse)radio.Template.FindName("Outer", radio);
            Assert.Equal(Hex("Light", "Aiu.Border"), ((SolidColorBrush)outer.Stroke).Color);
            Assert.Equal(Hex("Light", "Aiu.InputBackground"), ((SolidColorBrush)outer.Fill).Color);
            radio.IsChecked = true;
            view.UpdateLayout();
            var dot = (System.Windows.Shapes.Ellipse)radio.Template.FindName("Dot", radio);
            Assert.Equal(Visibility.Visible, dot.Visibility);
            Assert.Equal(Hex("Light", "Aiu.Accent"), ((SolidColorBrush)dot.Fill).Color);
            view.Theme = UiTheme.Dark;
            view.UpdateLayout();
            Assert.Equal(Hex("Dark", "Aiu.Accent"), ((SolidColorBrush)dot.Fill).Color);

            var box = Visual<CheckBox>(view).First(c => c.DataContext is AskOption);
            var mark = (System.Windows.Shapes.Path)box.Template.FindName("Mark", box);
            Assert.Equal(Hex("Dark", "Aiu.Accent"), ((SolidColorBrush)mark.Stroke).Color);

            var card = Visual<Border>(view).First(b => b.CornerRadius == new CornerRadius(6) && b.Padding == new Thickness(10));
            Assert.Equal(Hex("Dark", "Aiu.CardBackground"), ((SolidColorBrush)card.Background).Color);

            // Closed card: state text plus a decorative glyph chosen by State.
            radioCard.CancelCommand.Execute(null);
            view.UpdateLayout();
            var line = Visual<TextBlock>(view).First(t => t.Text == radioCard.StateText);
            Assert.Equal(Visibility.Visible, ((UIElement)line.Parent).Visibility);
            var icon = Visual<TextBlock>((DependencyObject)line.Parent).First(t => t.FontFamily.Source == "Segoe MDL2 Assets");
            Assert.Equal("\uE711", icon.Text);
            Assert.Equal(string.Empty, System.Windows.Automation.AutomationProperties.GetName(icon));
        });
    }

    [Fact]
    public void Semua_kontrol_punya_nama_aksesibilitas()
    {
        Sta(() =>
        {
            var (view, vm) = ViewWithModel();
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", NewCard(new("a", "Pilih?", Aiutocad.Core.AskUser.QuestionType.Choice, Options: ["x", "y"]))));
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", NewCard(new("b", "Banyak?", Aiutocad.Core.AskUser.QuestionType.MultiChoice, Options: ["p", "q"]))));
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", NewCard(new("c", "Nama?", Aiutocad.Core.AskUser.QuestionType.Text))));
            Layout(view);
            var controls = Visual<Control>(view).Where(c => c is Button or ComboBox or TextBox or RadioButton or CheckBox
                && c is not TextBox { IsReadOnly: true, DataContext: ChatItem }).ToList();
            Assert.True(controls.Count >= 10);
            foreach (var c in controls)
            {
                var name = System.Windows.Automation.AutomationProperties.GetName(c);
                Assert.False(string.IsNullOrWhiteSpace(name), $"{c.GetType().Name} tanpa nama");
            }
        });
    }

    [Fact]
    public void IconGlyph_tersembunyi_dari_pembaca_layar_dan_nama_tombol_tetap_teks_resource()
    {
        Sta(() =>
        {
            var peer = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(new IconGlyph { Text = "\uE724" });
            Assert.False(peer.IsControlElement());
            Assert.False(peer.IsContentElement());

            var (view, vm) = ViewWithModel();
            Layout(view);
            Assert.All(Visual<IconGlyph>(view), g => Assert.False(System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(g).IsControlElement()));
            Assert.True(Visual<IconGlyph>(view).Count() >= 2);
            foreach (var (cmd, key) in new[] { (vm.RefreshCommand, "ButtonRefresh"), (vm.SendCommand, "ButtonSend") })
            {
                var b = Visual<Button>(view).First(x => x.Command == cmd);
                Assert.Equal(vm.Texts[key], System.Windows.Automation.AutomationProperties.GetName(b));
            }
        });
    }

    [Fact]
    public void Fokus_pindah_ke_tombol_lain_saat_Kirim_atau_Stop_menyusut()
    {
        Sta(() =>
        {
            var (view, vm) = ViewWithModel();
            var window = new Window { Content = view, Width = 400, Height = 600, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
            try
            {
                window.Show();
                view.UpdateLayout();
                Button Find(System.Windows.Input.ICommand c) => Visual<Button>(view).First(b => b.Command == c);
                var (send, stop) = (Find(vm.SendCommand), Find(vm.StopCommand));
                vm.Input = "go"; // enables Send
                Assert.True(send.Focus(), "window could not take keyboard focus in this environment");
                Assert.Same(send, System.Windows.Input.Keyboard.FocusedElement);

                _ = vm.SendAsync();
                Pump();
                Assert.Equal(ChatStatus.Busy, vm.Status);
                Assert.Same(stop, System.Windows.Input.Keyboard.FocusedElement);

                vm.StopCommand.Execute(null);
                // Back to Ready (hung fake is cancelled; continuation needs the dispatcher, so only check the move away from a collapsed Stop).
            }
            finally
            {
                window.Close();
            }

            static void Pump()
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () => frame.Continue = false);
                System.Windows.Threading.Dispatcher.PushFrame(frame);
            }
        });
    }

    private static IEnumerable<T> Visual<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T t)
            {
                yield return t;
            }
            foreach (var d in Visual<T>(child))
            {
                yield return d;
            }
        }
    }

    [Fact]
    public void Kartu_ask_user_dan_pesan_mengikuti_tema_dan_fokus_terlihat()
    {
        Sta(() =>
        {
            var view = NewView();
            var vm = (ChatViewModel)view.DataContext;
            var card = new AskUserCardViewModel(
                new Aiutocad.Core.AskUser.AskUserParams([new Aiutocad.Core.AskUser.Question("t", "Nama?", Aiutocad.Core.AskUser.QuestionType.Text)]),
                new Aiutocad.Ui.Resources.Texts(CultureInfo.GetCultureInfo("en")));
            vm.Messages.Add(new ChatItem(MessageKind.Info, "info", null));
            vm.Messages.Add(new ChatItem(MessageKind.Ask, "", card));
            view.Measure(new Size(400, 600));
            view.Arrange(new Rect(0, 0, 400, 600));
            view.UpdateLayout();

            var button = Visual<Button>(view).First(b => b.Command == card.SubmitCommand);
            var prompt = Visual<TextBlock>(view).First(t => t.Text == "Nama?");
            var border = Visual<Border>(view).First(b => b.BorderThickness == new Thickness(1) && b.Padding == new Thickness(10));
            Assert.Equal(Hex("Light", "Aiu.ControlBackground"), ((SolidColorBrush)button.Background).Color); // Submit is disabled (empty answer): primary disabled look
            Assert.Equal(Hex("Light", "Aiu.Foreground"), ((SolidColorBrush)prompt.Foreground).Color);
            Assert.Equal(Hex("Light", "Aiu.Border"), ((SolidColorBrush)border.BorderBrush).Color);

            view.Theme = UiTheme.Dark;
            view.UpdateLayout();
            Assert.Equal(Hex("Dark", "Aiu.ControlBackground"), ((SolidColorBrush)button.Background).Color);
            Assert.Equal(Hex("Dark", "Aiu.Foreground"), ((SolidColorBrush)prompt.Foreground).Color);
            Assert.Equal(Hex("Dark", "Aiu.Border"), ((SolidColorBrush)border.BorderBrush).Color);

            // Pesan: kotak teks read-only punya garis 1 px (transparan) supaya fokus keyboard (Accent) terlihat.
            var message = Visual<TextBox>(view).First(t => t.Text == "info");
            Assert.Equal(new Thickness(1), message.BorderThickness);
        });
    }
}

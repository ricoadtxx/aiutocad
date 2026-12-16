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
            var border = Visual<Border>(view).First(b => b.BorderThickness == new Thickness(1) && b.Padding == new Thickness(6));
            Assert.Equal(Hex("Light", "Aiu.ControlBackground"), ((SolidColorBrush)button.Background).Color);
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

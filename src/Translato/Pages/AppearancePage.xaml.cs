using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Native;
using TextBlock = Microsoft.UI.Xaml.Controls.TextBlock;

namespace Translato.Pages;

public sealed partial class AppearancePage : Page
{
    private sealed record PresetItem(string Key, OverlayStyle? Style)
    {
        public override string ToString() => Loc.T(Key);
    }

    private bool _loading = true;
    private readonly List<PresetItem> _presets;
    private readonly (Button Button, Border Swatch) _textColor, _backColor, _outlineColor;
    private readonly WriteableBitmap _originalBitmap = new(PreviewRenderer.Width, PreviewRenderer.Height);
    private readonly WriteableBitmap _resultBitmap = new(PreviewRenderer.Width, PreviewRenderer.Height);
    private PreviewRenderer.Request? _wanted;
    private string? _shownKey;
    private OverlayWindow.PreviewScene? _shownScene;
    private bool _previewRunning;

    private static OverlayStyle Cur => SettingsStore.Current.Overlay;

    public AppearancePage()
    {
        InitializeComponent();
        PreviewOriginalImage.Source = _originalBitmap;
        PreviewResultImage.Source = _resultBitmap;
        FontBar.Closed += (_, _) => FontBar.Visibility = Visibility.Collapsed;

        _presets = OverlayStyle.Presets.Select(p => new PresetItem(p.Key, p.Style)).ToList();
        _presets.Add(new PresetItem("style.custom", null));
        PresetBox.ItemsSource = _presets;
        FillFonts();
        _loading = true;

        _textColor = ColorButton(TextColorCard, () => Cur.TextColor, v => Cur.TextColor = v);
        _backColor = ColorButton(BackColorCard, () => Cur.BackColor, v => Cur.BackColor = v);
        _outlineColor = ColorButton(OutlineColorCard, () => Cur.OutlineColor, v => Cur.OutlineColor = v);

    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var s = SettingsStore.Current;
        FontBar.IsOpen = false;
        FontBar.Visibility = Visibility.Collapsed;
        _loading = true;
        LiveViewBox.SelectedItem = LiveViewBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == s.LiveDisplay) ?? LiveViewBox.Items[0];
        FrameToggle.IsOn = s.LiveFrameAlways;

        LoadStyle();
    }

    private void FillFonts()
    {
        _loading = true;
        FontBox.Items.Clear();
        void Header(string key) => FontBox.Items.Add(new ComboBoxItem
        {
            Content = Loc.T(key),
            IsEnabled = false,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
        });
        void Font(string name) => FontBox.Items.Add(new ComboBoxItem
        {
            Content = name,
            Tag = name,
        });

        Header("font.group.recommended");
        foreach (var f in OverlayStyle.Fonts) Font(f);
        var custom = FontRegistry.Custom;
        if (custom.Count > 0)
        {
            Header("font.group.mine");
            foreach (var f in custom) Font(f);
        }
        Header("font.group.all");
        foreach (var f in FontRegistry.Installed.Except(OverlayStyle.Fonts)) Font(f);
        SelectFont(Cur.FontFamily);
        _loading = false;
    }

    private void SelectFont(string name)
    {
        var prev = _loading;
        _loading = true;
        FontBox.SelectedItem = FontBox.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => i.Tag is string t && string.Equals(t, name, StringComparison.OrdinalIgnoreCase))
            ?? FontBox.Items.OfType<ComboBoxItem>().First(i => i.Tag is string);
        _loading = prev;
    }

    private void Font_Family_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || FontBox.SelectedItem is not ComboBoxItem { Tag: string family }) return;
        Cur.FontFamily = family;
        StyleChanged();
    }

    private async void AddFont_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        foreach (var ext in new[] { ".ttf", ".otf", ".ttc" }) picker.FileTypeFilter.Add(ext);
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        try
        {
            var families = PreviewRenderer.ImportFont(file.Path);
            _shownKey = null;
            FillFonts();
            if (families.Count > 0)
            {
                Cur.FontFamily = families[0];
                SelectFont(families[0]);
                StyleChanged();
            }
            ShowFontBar(InfoBarSeverity.Success, Loc.F("font.added", string.Join(", ", families)));
        }
        catch (Exception ex)
        {
            Log.Error("Добавление шрифта", ex);
            ShowFontBar(InfoBarSeverity.Error, Loc.T("font.bad"));
        }
    }

    private void ShowFontBar(InfoBarSeverity severity, string message)
    {
        FontBar.Severity = severity;
        FontBar.Message = message;
        FontBar.IsOpen = true;
        FontBar.Visibility = Visibility.Visible;
    }

    private void LoadStyle()
    {
        _loading = true;
        var st = Cur;
        PresetBox.SelectedItem = _presets.FirstOrDefault(p => p.Style != null && SameStyle(p.Style, st)) ?? _presets[^1];
        if (PresetBox.SelectedItem is PresetItem { Style: null }) StyleExpander.IsExpanded = true;
        SelectFont(st.FontFamily);
        BoldToggle.IsOn = st.Bold;
        FontSlider.Value = Math.Round(st.FontScale * 100);
        OpacitySlider.Value = Math.Round(st.BackOpacity * 100);
        OutlineSlider.Value = st.Outline;
        CornerSlider.Value = st.CornerRadius;
        ShadowToggle.IsOn = st.Shadow;
        OriginalBox.SelectedIndex = !st.ShowOriginal ? 0 : st.OriginalGrouped ? 2 : 1;
        RomajiToggle.IsOn = st.ShowRomaji;
        UpdateSwatch(_textColor.Swatch, st.TextColor);
        UpdateSwatch(_backColor.Swatch, st.BackColor);
        UpdateSwatch(_outlineColor.Swatch, st.OutlineColor);
        _loading = false;
        UpdateLabels();
        QueuePreview();
    }

    private static bool SameStyle(OverlayStyle a, OverlayStyle b) =>
        a.Bold == b.Bold && a.TextColor == b.TextColor && a.BackColor == b.BackColor &&
        Math.Abs(a.BackOpacity - b.BackOpacity) < 0.01 && Math.Abs(a.Outline - b.Outline) < 0.01 && a.OutlineColor == b.OutlineColor &&
        a.Shadow == b.Shadow && Math.Abs(a.CornerRadius - b.CornerRadius) < 0.01;

    private void UpdateLabels()
    {
        FontValue.Text = $"{FontSlider.Value:0}%";
        OpacityValue.Text = $"{OpacitySlider.Value:0}%";
        OutlineValue.Text = $"{OutlineSlider.Value:0.#}";
        CornerValue.Text = $"{CornerSlider.Value:0}";
    }

    private void StyleChanged()
    {
        SettingsStore.Save();
        _loading = true;
        PresetBox.SelectedItem = _presets.FirstOrDefault(p => p.Style != null && SameStyle(p.Style, Cur)) ?? _presets[^1];
        _loading = false;
        UpdateLabels();
        QueuePreview();
        AppController.Instance.RefreshLiveAreas();
    }

    private void Original_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || OriginalBox.SelectedIndex < 0) return;
        Cur.ShowOriginal = OriginalBox.SelectedIndex > 0;
        if (Cur.ShowOriginal) Cur.OriginalGrouped = OriginalBox.SelectedIndex == 2;
        StyleChanged();
    }

    private void Preset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (PresetBox.SelectedItem is PresetItem { Style: null })
        {
            StyleExpander.IsExpanded = true;
            return;
        }
        if (PresetBox.SelectedItem is not PresetItem { Style: { } preset }) return;
        var scale = Cur.FontScale;
        var font = Cur.FontFamily;
        var (original, grouped, romaji) = (Cur.ShowOriginal, Cur.OriginalGrouped, Cur.ShowRomaji);
        SettingsStore.Current.Overlay = preset.Clone();
        SettingsStore.Current.Overlay.FontScale = scale;
        SettingsStore.Current.Overlay.FontFamily = font;
        SettingsStore.Current.Overlay.ShowOriginal = original;
        SettingsStore.Current.Overlay.OriginalGrouped = grouped;
        SettingsStore.Current.Overlay.ShowRomaji = romaji;
        SettingsStore.Save();
        LoadStyle();
        AppController.Instance.RefreshLiveAreas();
    }

    private void ResetStyle_Click(object sender, RoutedEventArgs e)
    {
        SettingsStore.Current.Overlay = new OverlayStyle { ShowOriginal = Cur.ShowOriginal, OriginalGrouped = Cur.OriginalGrouped, ShowRomaji = Cur.ShowRomaji };
        SettingsStore.Save();
        LoadStyle();
        AppController.Instance.RefreshLiveAreas();
    }

    private void Style_Slider_Changed(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading) return;
        if (ReferenceEquals(sender, FontSlider)) Cur.FontScale = e.NewValue / 100.0;
        else if (ReferenceEquals(sender, OpacitySlider)) Cur.BackOpacity = e.NewValue / 100.0;
        else if (ReferenceEquals(sender, OutlineSlider)) Cur.Outline = e.NewValue;
        else if (ReferenceEquals(sender, CornerSlider)) Cur.CornerRadius = e.NewValue;
        StyleChanged();
    }

    private void Style_Toggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (ReferenceEquals(sender, BoldToggle)) Cur.Bold = BoldToggle.IsOn;
        else if (ReferenceEquals(sender, RomajiToggle)) Cur.ShowRomaji = RomajiToggle.IsOn;
        else if (ReferenceEquals(sender, ShadowToggle)) Cur.Shadow = ShadowToggle.IsOn;
        StyleChanged();
    }

    private (Button, Border) ColorButton(CommunityToolkit.WinUI.Controls.SettingsCard card, Func<string> get, Action<string> set)
    {
        var swatch = new Border
        {
            Width = 32,
            Height = 20,
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            BorderBrush = (Brush)Application.Current.Resources["ControlStrokeColorDefaultBrush"],
        };
        var hexText = new TextBlock
        {
            MinWidth = 64,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            FontFamily = new FontFamily("Consolas"),
        };
        ColorPicker? picker = null;
        var flyout = new Flyout { Placement = FlyoutPlacementMode.Left, AreOpenCloseAnimationsEnabled = false };
        var button = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { hexText, swatch } },
            Flyout = flyout,
            Padding = new Thickness(10, 6, 8, 6),
        };
        if (card.Header is string header)
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, header);

        void Apply(System.Drawing.Color c)
        {
            var hex = OverlayStyle.ToHex(c);
            UpdateSwatch(swatch, hex);
            hexText.Text = hex;
            if (_loading || hex == get()) return;
            set(hex);
            StyleChanged();
        }

        flyout.Opening += (_, _) =>
        {
            var c = OverlayStyle.ParseColor(get(), System.Drawing.Color.White);
            var color = Windows.UI.Color.FromArgb(255, c.R, c.G, c.B);
            if (picker != null)
            {
                picker.Color = color;
                return;
            }
            picker = new ColorPicker
            {
                Color = color,
                IsAlphaEnabled = false,
                IsMoreButtonVisible = false,
                IsColorSliderVisible = true,
                IsColorChannelTextInputVisible = true,
                IsHexInputVisible = true,
            };
            picker.ColorChanged += (_, args) =>
                Apply(System.Drawing.Color.FromArgb(255, args.NewColor.R, args.NewColor.G, args.NewColor.B));
            flyout.Content = picker;
        };
        card.Content = button;
        return (button, swatch);
    }

    private void UpdateSwatch(Border swatch, string hex)
    {
        var c = OverlayStyle.ParseColor(hex, System.Drawing.Color.White);
        swatch.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, c.R, c.G, c.B));
        if (swatch.Parent is StackPanel { Children: [TextBlock text, ..] }) text.Text = OverlayStyle.ToHex(c);
    }

    private void LiveView_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LiveViewBox.SelectedItem is not ComboBoxItem item) return;
        SettingsStore.Update(s => s.LiveDisplay = (string)item.Tag);
    }

    private void Frame_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        SettingsStore.Update(s => s.LiveFrameAlways = FrameToggle.IsOn);
        AppController.Instance.RefreshLiveAreas();
    }

    private async void QueuePreview()
    {
        _wanted = PreviewRenderer.Current();
        if (_previewRunning) return;
        _previewRunning = true;
        try
        {
            while (_wanted is { } request && request.Key != _shownKey)
            {
                _shownKey = request.Key;
                try
                {
                    var (original, result) = await Task.Run(() => PreviewRenderer.Render(request));
                    if (_shownScene != request.Scene) Copy(original, _originalBitmap);
                    _shownScene = request.Scene;
                    Copy(result, _resultBitmap);
                }
                catch (Exception e)
                {
                    Log.Error("Предпросмотр", e);
                }
            }
        }
        finally
        {
            _previewRunning = false;
        }
    }

    private static void Copy(byte[] pixels, WriteableBitmap target)
    {
        pixels.CopyTo(0, target.PixelBuffer, 0, pixels.Length);
        target.Invalidate();
    }

    private void PreviewSelector_Changed(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (PreviewOriginalImage is null || PreviewResultImage is null) return;
        bool original = sender.SelectedItem == PreviewOriginalItem;
        PreviewOriginalImage.Opacity = original ? 1 : 0;
        PreviewResultImage.Opacity = original ? 0 : 1;
    }
}

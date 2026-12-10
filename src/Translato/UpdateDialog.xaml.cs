using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Translato.Core;
using TextBlock = Microsoft.UI.Xaml.Controls.TextBlock;

namespace Translato;

public sealed partial class UpdateDialog : ContentDialog
{
    private readonly UpdateInfo? _update;
    private readonly CancellationTokenSource _closed = new();

    public UpdateDialog(UpdateInfo update)
    {
        InitializeComponent();
        _update = update;
        TitleText.Text = Loc.T("upd.new.title");
        VersionText.Text = Loc.F("upd.new.versions", update.Version, Updates.CurrentVersion.ToString(3));
        NotesHeader.Text = Loc.T("upd.whatsnew");
        PrimaryButtonText = Loc.T("upd.now");
        CloseButtonText = Loc.T("upd.later");
        ShowNotes(update.Notes);
        Closed += (_, _) => _closed.Cancel();
    }

    public UpdateDialog(string version, string notes)
    {
        InitializeComponent();
        TitleText.Text = Loc.T("upd.whatsnew");
        VersionText.Text = Loc.F("upd.done", version);
        NotesHeader.Visibility = Visibility.Collapsed;
        CloseButtonText = Loc.T("upd.ok");
        DefaultButton = ContentDialogButton.Close;
        ShowNotes(notes);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        AutomationProperties.SetName(this, TitleText.Text);
        if (VisualTreeHelper.GetChildrenCount(this) == 0 || VisualTreeHelper.GetChild(this, 0) is not FrameworkElement root) return;
        foreach (var group in VisualStateManager.GetVisualStateGroups(root)) group.Transitions.Clear();
    }

    private void ShowNotes(string? body)
    {
        var items = ReleaseNotes.For(body, Loc.Current);
        NotesSection.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in items)
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var text = new TextBlock { Text = item, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(text, 1);
            row.Children.Add(new TextBlock { Text = "•" });
            row.Children.Add(text);
            NotesList.Children.Add(row);
        }
    }

    private async void Update_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (_update == null) return;
        args.Cancel = true;
        IsPrimaryButtonEnabled = false;
        ProgressSection.Visibility = Visibility.Visible;
        Progress.Visibility = Visibility.Visible;
        ShowProgress(0);
        try
        {
            await Updates.DownloadAndRestartAsync(_update, p => DispatcherQueue.TryEnqueue(() => ShowProgress(p)), _closed.Token);
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            Log.Error("Обновления", e);
            Progress.Visibility = Visibility.Collapsed;
            ProgressText.Text = Loc.F("upd.failed", Translato.Translation.TranslationService.Describe(e));
            IsPrimaryButtonEnabled = true;
        }
    }

    private void ShowProgress(int percent)
    {
        if (IsPrimaryButtonEnabled) return;
        Progress.Value = percent;
        ProgressText.Text = Loc.F("upd.downloading", percent);
    }
}

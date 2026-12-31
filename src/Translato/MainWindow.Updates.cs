using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Translato.Core;

namespace Translato;

public sealed partial class MainWindow
{
    private bool _updateDialogBusy;
    private string? _offeredVersion;

    private bool CanShowDialog =>
        !_updateDialogBusy && RootGrid.IsLoaded && AppWindow.IsVisible && !AppController.Instance.IsRebinding &&
        AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized } &&
        !VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot).Any(p => p.Child is ContentDialog);

    public async void OfferUpdate(bool again = false)
    {
        if (again) _offeredVersion = null;
        if (!CanShowDialog) return;
        if (Updates.JustUpdated)
        {
            await ShowWhatsNewAsync();
            return;
        }
        if (Updates.Pending is { } update && _offeredVersion != update.Version) await ShowUpdateAsync(update);
    }

    public async Task ShowUpdateAsync(UpdateInfo update)
    {
        if (!CanShowDialog) return;
        _offeredVersion = update.Version;
        await ShowDialogAsync(() => new UpdateDialog(update));
    }

    private async Task ShowWhatsNewAsync()
    {
        _updateDialogBusy = true;
        string? notes;
        try
        {
            notes = await Updates.CurrentNotesAsync();
        }
        catch (Exception e)
        {
            Log.Error("Что нового", e);
            Updates.PostponeWhatsNew();
            return;
        }
        finally
        {
            _updateDialogBusy = false;
        }
        if (!CanShowDialog) return;
        Updates.MarkSeen(Updates.CurrentVersion.ToString(3));
        if (ReleaseNotes.For(notes, Loc.Current).Count > 0)
            await ShowDialogAsync(() => new UpdateDialog(Updates.CurrentVersion.ToString(3), notes!));
    }

    private async Task ShowDialogAsync(Func<UpdateDialog> create)
    {
        _updateDialogBusy = true;
        try
        {
            var dialog = create();
            dialog.XamlRoot = RootGrid.XamlRoot;
            dialog.RequestedTheme = RootGrid.ActualTheme;
            await dialog.ShowAsync();
        }
        catch (Exception e)
        {
            Log.Error("Окно обновления", e);
        }
        finally
        {
            _updateDialogBusy = false;
        }
    }
}

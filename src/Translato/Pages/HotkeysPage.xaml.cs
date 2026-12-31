using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Translato.Core;
using Translato.Native;

namespace Translato.Pages;

public sealed partial class HotkeysPage : Page
{
    private static AppController C => AppController.Instance;

    private int _listeningFor = -1;

    public HotkeysPage()
    {
        InitializeComponent();
        ErrorBar.Closed += (_, _) => ErrorBar.Visibility = Visibility.Collapsed;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        C.HotkeyChanged += OnHotkeyChanged;
        C.StatusChanged += OnStatus;
        ErrorBar.IsOpen = false;
        ErrorBar.Visibility = Visibility.Collapsed;
        Show();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        C.HotkeyChanged -= OnHotkeyChanged;
        C.StatusChanged -= OnStatus;
        if (C.IsRebinding) C.CancelRebind();
    }

    private void OnHotkeyChanged() => DispatcherQueue.TryEnqueue(Show);

    private void OnStatus(StatusInfo st) => DispatcherQueue.TryEnqueue(() =>
    {
        if (st.Kind == StatusKind.Error && (st.Title == Loc.T("status.hotkeyBusy") || st.Title == Loc.T("status.hotkeyTaken")))
        {
            ErrorBar.Title = st.Title;
            ErrorBar.Message = st.Message;
            ErrorBar.IsOpen = true;
            ErrorBar.Visibility = Visibility.Visible;
        }
    });

    private void Show()
    {
        if (!C.IsRebinding) _listeningFor = -1;
        var s = SettingsStore.Current;

        KeyText.Text = _listeningFor == 0 ? "…" : C.HotkeyName;
        BindingHint.Text = Loc.T(_listeningFor == 0 ? "hk.select.listening" : "hk.select.desc");
        ChangeButton.Content = Loc.T(_listeningFor == 0 ? "common.cancel" : "hk.change");

        PinKeyText.Text = _listeningFor == 1 ? "…" : InputHook.Describe(s.PinHotkey);
        PinHint.Text = Loc.T(_listeningFor == 1 ? "hk.select.listening" : "hk.pin.desc");
        ChangePinButton.Content = Loc.T(_listeningFor == 1 ? "common.cancel" : "hk.change");
        ChangePinButton.IsEnabled = _listeningFor is -1 or 1;
        ChangeButton.IsEnabled = _listeningFor is -1 or 0;

        var cancel = s.CancelHotkey;
        bool isDefault = cancel is { Kind: "key", Vk: 0x1B, Mods: 0 };
        DismissKeyText.Text = $"{Loc.T("hk.dismiss.key")} / {InputHook.Describe(cancel)}";
        CopyKeyText.Text = AppController.CopyHotkeyName;
        CancelKeyText.Text = _listeningFor == 2 ? "…" : InputHook.Describe(cancel);
        CancelHint.Text = Loc.T(_listeningFor == 2 ? "hk.cancel.listening" : "hk.cancel.desc");
        ChangeCancelButton.Content = Loc.T(_listeningFor == 2 ? "common.cancel" : "hk.change");
        ChangeCancelButton.IsEnabled = _listeningFor is -1 or 2;
        ResetCancelButton.Visibility = isDefault || _listeningFor == 2 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Change_Click(object sender, RoutedEventArgs e) => Toggle(0);

    private void ChangePin_Click(object sender, RoutedEventArgs e) => Toggle(1);

    private void ChangeCancel_Click(object sender, RoutedEventArgs e) => Toggle(2);

    private void ResetCancel_Click(object sender, RoutedEventArgs e) => C.ResetCancelHotkey();

    private void Toggle(int action)
    {
        if (C.IsRebinding)
        {
            C.CancelRebind();
            return;
        }
        ErrorBar.IsOpen = false;
        ErrorBar.Visibility = Visibility.Collapsed;
        _listeningFor = action;
        C.BeginRebind(action, _ => DispatcherQueue.TryEnqueue(() =>
        {
            _listeningFor = -1;
            Show();
        }));
        Show();
    }
}

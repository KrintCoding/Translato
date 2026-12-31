using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Translato.Native;
using Translato.Ocr;
using Translato.Translation;

namespace Translato.Core;

public enum StatusKind { Info, Working, Success, Warning, Error }

public sealed record StatusInfo(StatusKind Kind, string Title, string Message = "");

public sealed class AppController
{
    public static AppController Instance { get; } = new();

    private DispatcherQueue _dq = null!;
    private InputHook _input = null!;
    private OverlayWindow _overlay = null!;
    private StatusToast _toast = null!;
    private static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(3), ErrorTime = TimeSpan.FromSeconds(7);
    private DispatcherQueueTimer _hoverTimer = null!;
    private readonly List<LiveArea> _live = new();
    private readonly ScreenOcr _ocr = new();
    private readonly TranslationService _translator = new();
    private CancellationTokenSource? _cts;

    private int _gen;
    private bool _busy;
    private (RECT Area, System.Drawing.Bitmap? Shot)? _pending;
    private string? _lastRawSig, _shownSig;
    private Action<HotkeyBinding?>? _rebindCallback;
    private int _rebindAction;
    private HotkeyBinding? _prevBinding;
    private DateTime _reboundAt;

    public StatusInfo Status { get; private set; } = new(StatusKind.Info, Loc.T("status.starting"));
    public event Action<StatusInfo>? StatusChanged;
    public event Action? HotkeyChanged;
    public event Action? RegionChanged;
    public event Action? LiveChanged;

    public uint AccentColor { get; set; } = Native.Win32.Rgb(0, 120, 212);

    public static AppSettings Settings => SettingsStore.Current;

    public string HotkeyName => InputHook.Describe(Settings.Hotkey);
    public string HotkeyShortName => InputHook.Describe(Settings.Hotkey, shortName: true);
    public string PinHotkeyName => InputHook.Describe(Settings.PinHotkey);

    private HotkeyBinding[] Bindings => _overlay.IsShown && !_picking
        ? [Settings.Hotkey, Settings.PinHotkey, Settings.CancelHotkey, CopyHotkey]
        : [Settings.Hotkey, Settings.PinHotkey];

    private static readonly HotkeyBinding CopyHotkey = HotkeyBinding.Key(0x43, Native.Win32.MOD_CONTROL);
    public static string CopyHotkeyName => InputHook.Describe(CopyHotkey);

    private bool _picking;
    private (RECT Area, string Text) _shownText;

    private static HotkeyBinding[] AllBindings => [Settings.Hotkey, Settings.PinHotkey, Settings.CancelHotkey, CopyHotkey];

    public void Start(DispatcherQueue dq)
    {
        _dq = dq;
        _overlay = new OverlayWindow();
        _overlay.Dismissed += () => Dismiss(byUser: true);
        _overlay.ShownChanged += UpdateBindings;
        _toast = new StatusToast(dq);

        _input = new InputHook();
        _input.Triggered += action => _dq.TryEnqueue(() => OnHotkey(action));
        _input.Captured += b => _dq.TryEnqueue(() => FinishRebind(b));
        _input.BindFailed += (index, b) => _dq.TryEnqueue(() =>
        {
            if (index >= 2) return;
            if (_prevBinding is { } prev && index == _rebindAction && _rebindAction != 2 && DateTime.UtcNow - _reboundAt < TimeSpan.FromSeconds(5))
            {
                _prevBinding = null;
                int target = _rebindAction;
                SettingsStore.Update(s => { if (target == 1) s.PinHotkey = prev; else s.Hotkey = prev; });
                _input.Set(Bindings);
            }
            SetStatus(StatusKind.Error, Loc.T("status.hotkeyBusy"), Loc.F("status.hotkeyBusy.msg", InputHook.Describe(b)));
            HotkeyChanged?.Invoke();
        });
        _input.Start(Bindings);

        _hoverTimer = dq.CreateTimer();
        _hoverTimer.Interval = TimeSpan.FromMilliseconds(100);
        _hoverTimer.IsRepeating = true;
        _hoverTimer.Tick += (_, _) =>
        {
            Native.Win32.GetCursorPos(out var pt);
            foreach (var live in _live.ToList()) live.UpdateHover(pt);
        };

        _testMode = Environment.GetEnvironmentVariable("TRANSLATO_TEST_PIN") != null;
        if (!_testMode) dq.TryEnqueue(RestoreLiveAreas);

        if (Environment.GetEnvironmentVariable("TRANSLATO_TEST_PIN") is { } pin &&
            pin.Split(',').Select(v => int.TryParse(v, out var n) ? n : -1).ToArray() is [>= 0 and var x, >= 0 and var y, > 0 and var w, > 0 and var h])
            dq.TryEnqueue(() => AddLiveArea(new RECT(x, y, x + w, y + h)));

        if (!ScreenOcr.IsAvailable(Settings.SourceLang))
            SetStatus(StatusKind.Warning, Loc.T("status.noOcr"), Loc.F("status.noOcr.msg", Languages.Get(Settings.SourceLang).NativeName));
        else
            SetReady();
    }

    private static void WarmUpOcr()
    {
        if (!ScreenOcr.UseBuiltin) return;
        var model = RapidEngine.ModelFor(Settings.SourceLang) ?? RapidEngine.Model.Multi;
        _ = Task.Run(() => RapidEngine.Preload(model));
    }

    public void Shutdown()
    {
        _shuttingDown = true;
        _hoverTimer?.Stop();
        _displayTimer?.Stop();
        foreach (var live in _live.ToList()) live.Dispose();
        _cts?.Cancel();
        _input?.Dispose();
        _overlay?.Dispose();
        _toast?.Dispose();
    }

    public void SetReady() =>
        SetStatus(StatusKind.Info, Loc.T("status.ready"), Loc.F("status.ready.msg", HotkeyName));

    public void SetStatus(StatusKind kind, string title, string message = "")
    {
        Status = new StatusInfo(kind, title, message);
        StatusChanged?.Invoke(Status);
    }

    private void OnHotkey(int action)
    {
        if (_rebindCallback != null) return;
        if (action == 2)
        {
            if (_overlay.IsShown && !_picking) Dismiss(byUser: true);
        }
        else if (action == 3)
        {
            if (_overlay.IsShown && !_picking) CopyTranslation();
        }
        else if (action == 1) PinArea();
        else SelectAndTranslate();
    }

    private async void CopyTranslation()
    {
        var (area, text) = _shownText;
        int gen = _gen;
        bool copied = await ClipboardText.SetAsync(_overlay.Handle, text);
        if (gen == _gen && _overlay.IsShown) _toast.Message(area, Loc.T(copied ? "status.copied" : "status.copyFailed"), NoticeTime);
    }

    private void UpdateBindings()
    {
        if (_rebindCallback == null && !_shuttingDown) _input.Set(Bindings, wait: true);
    }

    public void SelectAndTranslate()
    {
        if (SelectionWindow.IsActive) return;
        Dismiss();
        WarmUpOcr();
        SelectionWindow.Pick(AccentColor, (rect, shot) =>
        {
            if (rect is not { } r || shot == null)
            {
                SetStatus(StatusKind.Info, Loc.T("status.selectCanceled"), "");
                return;
            }
            SettingsStore.Update(s => s.Region = new ScreenRegion { X = r.Left, Y = r.Top, Width = r.Width, Height = r.Height });
            RegionChanged?.Invoke();
            _shownSig = null;
            StartJob(auto: false, r, shot);
        });
    }

    public void TranslateLastRegion()
    {
        Dismiss();
        _shownSig = null;
        StartJob(auto: false);
    }

    public void TranslateFullScreen()
    {
        Dismiss();
        _shownSig = null;
        StartJob(auto: false, Native.Win32.MonitorUnderCursor());
    }

    public void Dismiss(bool byUser = false)
    {
        _gen++;
        DropPending();
        _cts?.Cancel();
        _overlay.Hide();
        _toast.Hide();
        _shownSig = null;
        if (byUser) SetReady();
    }

    private void DropPending()
    {
        _pending?.Shot?.Dispose();
        _pending = null;
    }

    public void ResetRegion()
    {
        SettingsStore.Update(s => s.Region = null);
        Dismiss();
        RegionChanged?.Invoke();
        SetReady();
    }

    public const int MaxLiveAreas = 4;

    public int LiveCount => _live.Count;

    public void PinArea()
    {
        if (SelectionWindow.IsActive) return;
        _toast.Hide();
        WarmUpOcr();
        _picking = true;
        if (_overlay.IsShown) UpdateBindings();
        SelectionWindow.Pick(AccentColor, (rect, shot) =>
        {
            _picking = false;
            if (_overlay.IsShown) UpdateBindings();
            shot?.Dispose();
            if (rect is not { } r)
            {
                SetStatus(StatusKind.Info, Loc.T("status.selectCanceled"), "");
                return;
            }
            AddLiveArea(r);
        });
    }

    public void AddLiveArea(RECT r) => AddLiveArea(r, null, announce: true);

    private void AddLiveArea(RECT r, PinnedArea? home, bool announce)
    {
        if (_live.Count >= MaxLiveAreas) _live[0].Dispose();
        var live = new LiveArea(_dq, r, _translator, home);
        live.Changed += SaveLiveAreas;
        live.Closed += a =>
        {
            _live.Remove(a);
            _toast.Hide();
            if (_live.Count == 0) _hoverTimer.Stop();
            if (_shuttingDown) return;
            SaveLiveAreas();
            LiveChanged?.Invoke();
            SetReady();
        };
        live.Failed += (a, msg, notify) =>
        {
            SetStatus(StatusKind.Error, Loc.T("status.error"), msg);
            if (notify) _toast.Message(a.Area, msg, ErrorTime);
        };
        _live.Add(live);
        _hoverTimer.Start();
        SaveLiveAreas();
        LiveChanged?.Invoke();
        if (announce) SetStatus(StatusKind.Success, Loc.T("status.pinned"), Loc.T("status.pinned.msg"));
    }

    private bool _shuttingDown, _testMode;
    private readonly List<PinnedArea> _parked = [];
    private List<Display> _displays = [];
    private DispatcherQueueTimer? _displayTimer;

    private void SaveLiveAreas()
    {
        if (_testMode) return;
        SettingsStore.Update(s => s.PinnedAreas = _live.Select(a => a.Home).Concat(_parked).ToList());
    }

    private void RestoreLiveAreas()
    {
        _displays = Displays.All();
        _parked.AddRange(Settings.PinnedAreas);
        RestoreParked();
    }

    private void RestoreParked()
    {
        foreach (var a in _parked.ToList())
        {
            if (_live.Count >= MaxLiveAreas) return;
            if (Displays.Place(a, _displays) is not { } r) continue;
            _parked.Remove(a);
            AddLiveArea(r, a, announce: false);
        }
    }

    public void OnDisplaysChanged()
    {
        if (_displayTimer == null)
        {
            _displayTimer = _dq.CreateTimer();
            _displayTimer.Interval = TimeSpan.FromMilliseconds(700);
            _displayTimer.IsRepeating = false;
            _displayTimer.Tick += (_, _) => ApplyDisplays();
        }
        _displayTimer.Stop();
        _displayTimer.Start();
    }

    private void ApplyDisplays()
    {
        if (_shuttingDown) return;
        var displays = Displays.All();
        if (displays.Count == 0 || displays.SequenceEqual(_displays)) return;
        _displays = displays;
        foreach (var live in _live.ToList())
        {
            if (Displays.Place(live.Home, displays) is { } r)
            {
                live.Relocate(r);
                continue;
            }
            live.Home.Paused = live.Paused;
            _parked.Add(live.Home);
            live.Dispose();
        }
        RestoreParked();
    }

    public void RefreshLiveAreas()
    {
        foreach (var live in _live) live.Refresh();
    }

    public void ClearLiveAreas()
    {
        _parked.Clear();
        foreach (var live in _live.ToList()) live.Dispose();
        SaveLiveAreas();
        SetReady();
    }

    public void LanguagesChanged()
    {
        _shownSig = null;
        _lastRawSig = null;
        foreach (var live in _live.ToList()) live.Invalidate();
    }

    public void ProviderChanged()
    {
        _translator.ClearCache();
        foreach (var live in _live.ToList()) live.Invalidate();
    }

    public string? LastDetectedLanguage { get; private set; }

    private RECT CurrentArea()
    {
        var r = Settings.Region;
        return r != null ? new RECT(r.X, r.Y, r.X + r.Width, r.Y + r.Height) : Native.Win32.MonitorUnderCursor();
    }

    public bool IsRebinding => _rebindCallback != null;

    public void BeginRebind(int action, Action<HotkeyBinding?> onDone)
    {
        _rebindAction = action;
        _rebindCallback = onDone;
        _input.Set(listening: true, anyKey: action == 2);
    }

    public void CancelRebind() => FinishRebind(null);

    public void ResetCancelHotkey()
    {
        SettingsStore.Update(s => s.CancelHotkey = HotkeyBinding.Key(0x1B, 0));
        UpdateBindings();
        HotkeyChanged?.Invoke();
    }

    private static bool Same(HotkeyBinding a, HotkeyBinding b) =>
        a.Kind == b.Kind && (a.Kind == "mouse" ? a.Button == b.Button : a.Vk == b.Vk && a.Mods == b.Mods);

    private void FinishRebind(HotkeyBinding? binding)
    {
        var cb = _rebindCallback;
        _rebindCallback = null;
        int action = _rebindAction;
        if (binding != null && AllBindings.Where((_, i) => i != action).Any(other => Same(binding, other)))
        {
            _input.Set(Bindings, listening: false);
            SetStatus(StatusKind.Error, Loc.T("status.hotkeyTaken"), Loc.F("status.hotkeyTaken.msg", InputHook.Describe(binding)));
            HotkeyChanged?.Invoke();
            cb?.Invoke(null);
            return;
        }
        if (binding != null)
        {
            _prevBinding = AllBindings[action];
            _reboundAt = DateTime.UtcNow;
            SettingsStore.Update(s =>
            {
                if (action == 2) s.CancelHotkey = binding;
                else if (action == 1) s.PinHotkey = binding;
                else s.Hotkey = binding;
            });
        }
        _input.Set(Bindings, listening: false);
        HotkeyChanged?.Invoke();
        if (binding != null) SetStatus(StatusKind.Success, Loc.T("status.hotkeySet"), action == 0 ? Loc.F("status.ready.msg", InputHook.Describe(binding)) : InputHook.Describe(binding));
        cb?.Invoke(binding);
    }

    private void ShowSameLanguage(RECT area, string target)
    {
        SetStatus(StatusKind.Info, Loc.T("status.sameLang"), Loc.F("status.sameLang.msg", Languages.Get(target).NativeName));
        _toast.Message(area, Loc.T("status.sameLang"), NoticeTime);
    }

    private async void StartJob(bool auto, RECT? area = null, System.Drawing.Bitmap? shot = null)
    {
        var a = area ?? CurrentArea();
        if (!auto) _toast.Working(a, Loc.T("status.recognizing"));
        if (_busy)
        {
            if (auto) shot?.Dispose();
            else
            {
                DropPending();
                _pending = (a, shot);
            }
            return;
        }
        _busy = true;
        int gen = ++_gen;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var sw = Stopwatch.StartNew();
        if (!auto)
        {
            SetStatus(StatusKind.Working, Loc.T("status.recognizing"));
            _translator.Warmup();
        }
        try
        {
            var src = Settings.SourceLang;
            var tgt = Settings.TargetLang;
            var options = new OcrOptions(Settings.UpscaleSmallText, Settings.EnhanceImage && !auto);
            var all = shot != null
                ? await Task.Run(() => _ocr.RecognizeAsync(shot, src, options, ct), ct)
                : await Task.Run(() => _ocr.RecognizeAsync(a, src, options, ct), ct);
            var blocks = TextLayout.ToTranslate(all, src, tgt);
            bool detect = Languages.IsAuto(src);
            if (detect)
            {
                src = blocks.Count > 0
                    ? LanguageDetector.Detect(string.Join("\n", blocks.Select(b => b.Text))) ?? Languages.AutoCode
                    : _ocr.DetectedLanguage;
                LastDetectedLanguage = Languages.IsAuto(src) ? null : src;
            }
            var tOcr = sw.Elapsed.TotalSeconds;
            if (gen != _gen) return;

            var sig = string.Join("\n", blocks.Select(b => b.Text));
            if (auto)
            {
                bool stable = sig == _lastRawSig;
                _lastRawSig = sig;
                if (!stable || sig == _shownSig) return;
            }
            _shownSig = sig;

            if (blocks.Count == 0)
            {
                _overlay.Hide();
                if (!auto)
                {
                    if (detect && all.Any(b => b.Text.Count(char.IsLetter) >= 2)) ShowSameLanguage(a, tgt);
                    else
                    {
                        SetStatus(StatusKind.Warning, Loc.T("status.noText"), Loc.T("status.noText.msg"));
                        _toast.Message(a, Loc.T("status.noText"), NoticeTime);
                    }
                }
                return;
            }

            if (!auto)
            {
                SetStatus(StatusKind.Working, Loc.T("status.translating"));
                _toast.Working(a, Loc.T("status.translating"));
            }
            var outcome = await _translator.TranslateAsync(blocks.Select(b => b.Text).ToList(), src, tgt, ct);
            if (gen != _gen) return;
            for (int i = 0; i < blocks.Count; i++)
            {
                blocks[i].Translation = outcome.Texts[i];
                blocks[i].Failed = outcome.Failed[i];
                blocks[i].Lang = src;
            }
            if (Languages.IsAuto(src) && TextLayout.IsUnchanged(blocks))
            {
                _overlay.Hide();
                SetStatus(StatusKind.Info, Loc.T("status.nothing"));
                _toast.Message(a, Loc.T("status.nothing"), NoticeTime);
                return;
            }
            if (Settings.Overlay.ShowRomaji) await Task.Run(() => blocks.ForEach(b => _ = b.Reading), ct);
            if (gen != _gen) return;

            var monitor = Native.Win32.MonitorOf(a);
            TextLayout.Arrange(blocks, all, a.Width, a.Height, new System.Drawing.RectangleF(monitor.Left - a.Left, monitor.Top - a.Top, monitor.Width, monitor.Height));
            _shownText = (a, TextLayout.PlainText(blocks));
            _overlay.Show(monitor, a, blocks, clickThrough: auto, Settings.Overlay);
            if (outcome.Error != null && outcome.Failed.Any(f => f)) _toast.Message(a, outcome.Error, ErrorTime);
            else _toast.Hide();

            var total = sw.Elapsed.TotalSeconds;
            if (outcome.Error != null)
            {
                SetStatus(outcome.Failed.Any(f => f) ? StatusKind.Error : StatusKind.Warning,
                    Loc.T(outcome.Failed.Any(f => f) ? "status.partial" : "status.fallback"), outcome.Error);
            }
            else
            {
                var msg = auto ? outcome.ProviderName : Loc.F("status.done.hint", outcome.ProviderName);
                if (detect && !Languages.IsAuto(src)) msg = $"{Languages.Get(src).NativeName} → {Languages.Get(tgt).NativeName} · {msg}";
                SetStatus(StatusKind.Success, Loc.F("status.done", total), msg);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            Log.Error("Перевод", e);
            if (gen != _gen) return;
            var message = TranslationService.Describe(e);
            SetStatus(StatusKind.Error, Loc.T("status.error"), message);
            _toast.Message(a, message, ErrorTime);
        }
        finally
        {
            shot?.Dispose();
            _busy = false;
            if (_pending is { } p)
            {
                _pending = null;
                StartJob(auto: false, p.Area, p.Shot);
            }
        }
    }
}

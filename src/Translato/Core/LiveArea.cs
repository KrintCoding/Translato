using System.Drawing;
using Microsoft.UI.Dispatching;
using Translato.Native;
using Translato.Ocr;
using Translato.Translation;

namespace Translato.Core;

public sealed class LiveArea : IDisposable
{
    private readonly DispatcherQueue _dq;
    private readonly DispatcherQueueTimer _timer;
    private readonly OverlayWindow _overlay = new();
    private readonly LiveFrame _frame = new();
    private readonly LiveToolbar _toolbar = new();
    private readonly ScreenOcr _ocr = new();
    private readonly TranslationService _translator;
    private readonly CancellationTokenSource _cts = new();
    private CancellationTokenSource? _run;
    private float _scale;

    private bool _busy, _disposed, _hovered, _adjusting;
    private int _version;
    private RECT _moveFrom;
    private long _lastFingerprint, _coarseAtOcr;
    private readonly HashSet<long> _knownPrints = new();
    private const int MaxKnownPrints = 64;
    private string? _lastNotice;
    private DateTime _nextNotice;
    private DateTime _lastOcrAt;
    private static readonly TimeSpan OcrGap = TimeSpan.FromMilliseconds(300), SmallChangeGap = TimeSpan.FromSeconds(1);
    private DateTime _retryAfter;
    private DateTime? _retryLinesAt;
    private int _lineRetries, _quotaRetries;
    private DateTime _hoverLeftAt;
    private string? _lastRawSig, _shownSig;
    private List<TextBlock> _blocks = [];
    private RectangleF _panelRect;
    private readonly LineHistory _history = new();

    public PinnedArea Home { get; private set; }
    public RECT Area { get; private set; }
    public RECT Monitor { get; private set; }
    public bool Paused { get; private set; }
    public bool ShowingOriginal { get; private set; }
    public bool PanelMode { get; private set; }

    public event Action<LiveArea>? Closed;
    public event Action? Changed;
    public event Action<LiveArea, string, bool>? Failed;

    public LiveArea(DispatcherQueue dq, RECT area, TranslationService translator, PinnedArea? home = null)
    {
        _dq = dq;
        Area = area;
        Monitor = Win32.MonitorOf(area);
        _scale = Win32.DpiOfMonitor(area) / 96f;
        _translator = translator;
        PanelMode = home?.Panel ?? SettingsStore.Current.LiveDisplay == "panel";
        Paused = home?.Paused ?? false;
        Home = home is { ScreenWidth: > 0 } ? home : Displays.Describe(area, Monitor, PanelMode, Displays.All());

        _toolbar.Clicked += OnToolbar;
        _toolbar.Moving += (dx, dy) =>
        {
            if (!_adjusting) _moveFrom = Area;
            Preview(Offset(_moveFrom, dx, dy));
        };
        _toolbar.Moved += (dx, dy) => SetArea(Offset(_adjusting ? _moveFrom : Area, dx, dy));
        _frame.Resizing += r =>
        {
            if (!_adjusting) _moveFrom = Area;
            Preview(r);
        };
        _frame.Resized += SetArea;

        _timer = dq.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(250);
        _timer.IsRepeating = true;
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        UpdateFrame();
        Tick();
    }

    public void UpdateHover(POINT cursor)
    {
        if (_disposed) return;
        var zone = _frame.IsShown ? _frame.HitZone : Inflate(Area, (int)(8 * _scale));
        if (PanelMode && _panelRect.Width > 0)
            zone = Union(zone, new RECT((int)_panelRect.Left + Monitor.Left, (int)_panelRect.Top + Monitor.Top,
                (int)_panelRect.Right + Monitor.Left, (int)_panelRect.Bottom + Monitor.Top));
        bool over = _adjusting || _frame.IsDragging || _toolbar.IsDragging || Contains(zone, cursor) ||
                    (_toolbar.IsShown && Contains(Inflate(_toolbar.Bounds, (int)(6 * _scale)), cursor));
        if (over && !_hovered && !_adjusting && !Win32.CursorVisible()) over = false;
        if (over) _hoverLeftAt = DateTime.MinValue;
        else if (_hovered)
        {
            if (_hoverLeftAt == DateTime.MinValue) _hoverLeftAt = DateTime.UtcNow;
            if (DateTime.UtcNow - _hoverLeftAt < TimeSpan.FromMilliseconds(800)) return;
        }
        if (over != _hovered)
        {
            _hovered = over;
            if (over) ShowToolbar(Area);
            else _toolbar.Hide();
            UpdateFrame();
        }
        if (over) _toolbar.UpdateHover(cursor);
    }

    private void ShowToolbar(RECT area)
    {
        _toolbar.Paused = Paused;
        _toolbar.ShowingOriginal = ShowingOriginal;
        _toolbar.PanelMode = PanelMode;
        var (w, h) = LiveToolbar.SizeFor(_scale);
        int gap = (int)(10 * _scale);
        int x = Math.Clamp(area.Right - w, Monitor.Left, Monitor.Right - w);
        int y = area.Top - h - gap >= Monitor.Top ? area.Top - h - gap : area.Top + gap;
        _toolbar.ShowAt(x, y, _scale);
    }

    private void UpdateFrame()
    {
        if (_disposed) return;
        var s = SettingsStore.Current;
        bool always = s.LiveFrameAlways || _shownSig == null || Paused;
        _frame.Update(Area, _scale, _hovered, always, AppController.Instance.AccentColor);
    }

    private void OnToolbar(LiveToolbar.Button b)
    {
        switch (b)
        {
            case LiveToolbar.Button.Pause:
                Paused = !Paused;
                if (!Paused)
                {
                    _lastFingerprint = 0;
                    _knownPrints.Clear();
                    _lastRawSig = null;
                }
                break;
            case LiveToolbar.Button.Original:
                ShowingOriginal = !ShowingOriginal;
                break;
            case LiveToolbar.Button.Panel:
                PanelMode = !PanelMode;
                Home.Panel = PanelMode;
                SettingsStore.Update(s => s.LiveDisplay = PanelMode ? "panel" : "overlay");
                Changed?.Invoke();
                break;
            case LiveToolbar.Button.Close:
                Dispose();
                return;
            default:
                return;
        }
        _toolbar.Paused = Paused;
        _toolbar.ShowingOriginal = ShowingOriginal;
        _toolbar.PanelMode = PanelMode;
        _toolbar.Refresh();
        UpdateFrame();
        Render();
    }

    private void Preview(RECT r)
    {
        _adjusting = true;
        _overlay.Hide();
        _frame.Update(r, _scale, hover: true, always: true, AppController.Instance.AccentColor);
        if (_toolbar.IsDragging) ShowToolbar(r);
    }

    private void SetArea(RECT r)
    {
        bool wasAdjusting = _adjusting;
        _adjusting = false;
        if (r.Left == Area.Left && r.Top == Area.Top && r.Right == Area.Right && r.Bottom == Area.Bottom)
        {
            if (wasAdjusting) Refresh();
            return;
        }
        var mon = Win32.MonitorOf(r);
        int w = Math.Min(r.Width, mon.Width), h = Math.Min(r.Height, mon.Height);
        int x = Math.Clamp(r.Left, mon.Left, mon.Right - w), y = Math.Clamp(r.Top, mon.Top, mon.Bottom - h);
        MoveTo(new RECT(x, y, x + w, y + h));
        Home = Displays.Describe(Area, Monitor, PanelMode, Displays.All());
        Changed?.Invoke();
    }

    public void Relocate(RECT r)
    {
        if (_disposed) return;
        if (Displays.Same(r, Area) && Displays.Same(Win32.MonitorOf(r), Monitor) && Win32.DpiOfMonitor(r) / 96f == _scale) return;
        _adjusting = false;
        MoveTo(r);
    }

    private void MoveTo(RECT r)
    {
        Area = r;
        Monitor = Win32.MonitorOf(r);
        _scale = Win32.DpiOfMonitor(r) / 96f;
        _blocks = [];
        Restart();
        _history.Clear();
        _overlay.Hide();
        if (_hovered) ShowToolbar(Area);
        UpdateFrame();
        Tick();
    }

    public void Invalidate()
    {
        if (_disposed) return;
        Restart();
        Tick();
    }

    private void Restart()
    {
        _version++;
        _run?.Cancel();
        _shownSig = null;
        _lastRawSig = null;
        _lastFingerprint = 0;
        _knownPrints.Clear();
        _retryAfter = DateTime.MinValue;
        _retryLinesAt = null;
        _lineRetries = 0;
        _quotaRetries = 0;
        _lastNotice = null;
        _nextNotice = DateTime.MinValue;
    }

    private static TimeSpan RetryPause(int attempt) => TimeSpan.FromSeconds(Math.Min(120, 8 << Math.Clamp(attempt - 1, 0, 4)));

    private void Report(string message, bool notify)
    {
        notify = notify && message != _lastNotice && DateTime.UtcNow >= _nextNotice;
        if (notify)
        {
            _lastNotice = message;
            _nextNotice = DateTime.UtcNow.AddMinutes(1);
        }
        Failed?.Invoke(this, message, notify);
    }

    private static RECT Offset(RECT r, int dx, int dy) => new(r.Left + dx, r.Top + dy, r.Right + dx, r.Bottom + dy);

    private async void Tick()
    {
        if (_busy || Paused || _disposed || _adjusting) return;
        if (DateTime.UtcNow < _retryAfter) return;
        _busy = true;
        using var run = _run = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        var ct = run.Token;
        int version = _version;
        try
        {
            var s = SettingsStore.Current;
            var src = s.SourceLang;
            var tgt = s.TargetLang;
            var options = new OcrOptions(s.UpscaleSmallText, Enhance: false);
            var area = Area;
            long lastFp = _lastFingerprint, coarseAtOcr = _coarseAtOcr;
            var known = _knownPrints.ToHashSet();
            bool retryLines = DateTime.UtcNow >= _retryLinesAt;
            bool settled = _lastRawSig == _shownSig && !retryLines;
            var sinceOcr = DateTime.UtcNow - _lastOcrAt;
            var (fp, coarse, result) = await Task.Run(async () =>
            {
                using var shot = WindowsOcr.CaptureUnderOverlay(area);
                var (print, rough) = WindowsOcr.Fingerprints(shot);
                if (settled && known.Contains(print)) return (print, rough, (List<TextBlock>?)null);
                if (print != lastFp && sinceOcr < (rough == coarseAtOcr ? SmallChangeGap : OcrGap)) return (print, rough, null);
                return (print, rough, await _ocr.RecognizeAsync(shot, src, options, ct));
            }, ct);
            if (_disposed || version != _version) return;
            bool imageStable = fp == lastFp;
            _lastFingerprint = fp;
            if (result == null) return;
            _lastOcrAt = DateTime.UtcNow;
            _coarseAtOcr = coarse;

            var blocks = TextLayout.ToTranslate(result, src, tgt);
            if (Languages.IsAuto(src))
                src = blocks.Count > 0
                    ? LanguageDetector.Detect(string.Join("\n", blocks.Select(b => b.Text))) ?? Languages.AutoCode
                    : _ocr.DetectedLanguage;

            var sig = TextLayout.Signature(blocks);
            var previous = _lastRawSig;
            bool stable = imageStable || sig == previous;
            _lastRawSig = sig;
            if (sig == _shownSig && !retryLines)
            {
                if (_knownPrints.Count >= MaxKnownPrints) _knownPrints.Clear();
                _knownPrints.Add(fp);
                return;
            }
            if (!stable)
            {
                bool growing = !string.IsNullOrEmpty(previous) && sig.StartsWith(previous.TrimEnd(), StringComparison.Ordinal);
                if (growing || !TextLayout.EndsSentence(sig) || TextLayout.Similar(sig, _shownSig)) return;
            }
            bool first = _shownSig == null;
            if (sig != _shownSig) _lineRetries = 0;
            _shownSig = sig;
            _retryLinesAt = null;
            _knownPrints.Clear();
            _knownPrints.Add(fp);

            if (blocks.Count > 0)
            {
                var context = _history.ContextFor(sig, src, tgt);
                var outcome = await _translator.TranslateAsync(blocks.Select(b => b.Text).ToList(), src, tgt, ct, context);
                if (_disposed || version != _version) return;
                if (!outcome.Failed.All(f => f)) _history.Add(sig);
                for (int i = 0; i < blocks.Count; i++)
                {
                    blocks[i].Translation = outcome.Texts[i];
                    blocks[i].Failed = outcome.Failed[i];
                    blocks[i].Lang = src;
                }
                if (s.Overlay.ShowRomaji) await Task.Run(() => blocks.ForEach(b => _ = b.Reading), ct);
                if (_disposed || version != _version) return;
                if (outcome.Error != null) Report(outcome.Error, outcome.Failed.Any(f => f));
                else _lastNotice = null;
                if (outcome.Failed.All(f => f))
                {
                    _shownSig = null;
                    _quotaRetries = outcome.Quota ? _quotaRetries + 1 : 0;
                    _retryAfter = DateTime.UtcNow + RetryPause(_quotaRetries);
                    if (_quotaRetries > 1) blocks = [];
                }
                else
                {
                    _quotaRetries = 0;
                    if (outcome.Failed.Any(f => f)) _retryLinesAt = DateTime.UtcNow + RetryPause(++_lineRetries);
                }
                if (Languages.IsAuto(src) && TextLayout.IsUnchanged(blocks)) blocks = [];
                TextLayout.Arrange(blocks, result, Area.Width, Area.Height,
                    new System.Drawing.RectangleF(Monitor.Left - Area.Left, Monitor.Top - Area.Top, Monitor.Width, Monitor.Height));
            }
            _blocks = blocks;
            Render();
            if (first) UpdateFrame();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            Log.Error("Закреплённая область", e);
            if (_disposed || version != _version) return;
            Report(TranslationService.Describe(e), notify: true);
            _shownSig = null;
            _lastRawSig = null;
            _knownPrints.Clear();
            _retryAfter = DateTime.UtcNow.AddSeconds(8);
        }
        finally
        {
            _run = null;
            _busy = false;
            if (!_disposed && version != _version) _dq.TryEnqueue(Tick);
        }
    }

    public void Refresh()
    {
        UpdateFrame();
        Render();
    }

    private void Render()
    {
        if (_disposed || _adjusting) return;
        var style = SettingsStore.Current.Overlay;
        int ox = Area.Left - Monitor.Left, oy = Area.Top - Monitor.Top;
        _panelRect = RectangleF.Empty;
        if (ShowingOriginal || _blocks.Count == 0)
        {
            _overlay.Hide();
            return;
        }
        _overlay.Present(Monitor, clickThrough: true, g =>
        {
            if (PanelMode) _panelRect = DrawPanel(g, ox, oy, style);
            else OverlayWindow.RenderLabels(g, _blocks, ox, oy, style);
        });
    }

    private RectangleF DrawPanel(Graphics g, int ox, int oy, OverlayStyle style)
    {
        var ordered = _blocks.OrderBy(b => Math.Round(b.Y0 / Math.Max(4, b.LineHeight))).ThenBy(b => b.X0).ToList();
        var text = string.Join("\n", ordered.Select(b => string.IsNullOrWhiteSpace(b.Translation) ? b.Text : b.Translation));
        var heights = ordered.Select(b => b.FontHeight > 0 ? b.FontHeight : b.LineHeight).OrderBy(v => v).ToList();
        double fh = Math.Clamp(heights[heights.Count / 2], 16 * _scale, 34 * _scale);
        double width = Math.Max(Area.Width, 280 * _scale);
        double x0 = Math.Clamp(ox, 0, Math.Max(0, Monitor.Width - width));
        var panel = new TextBlock
        {
            Text = text, Translation = text, Lines = 99, Align = TextAlign.Left,
            X0 = x0, X1 = x0 + width, Y0 = 0, Y1 = 1,
            LineHeight = fh, FontHeight = fh, RoomRight = width, RoomLeft = width, RoomDown = 100_000,
            Failed = ordered.All(b => b.Failed),
            Under = style.ShowRomaji ? string.Join("\n", ordered.Select(b => b.Reading).Where(r => r.Length > 0)) : "",
        };

        RectangleF size;
        using (var probe = new Bitmap(1, 1))
        using (var pg = Graphics.FromImage(probe))
            size = OverlayWindow.DrawLabel(pg, panel, 0, 0, style);
        float gap = 12 * _scale, h = size.Height;
        double y = oy + Area.Height + gap;
        if (y + h > Monitor.Height) y = oy - gap - h;
        if (y < 0) y = Math.Max(0, oy + Area.Height - h);
        double shift = y - size.Top;
        panel.Y0 += shift;
        panel.Y1 += shift;
        return OverlayWindow.DrawLabel(g, panel, 0, 0, style);
    }

    private static bool Contains(RECT r, POINT p) => p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
    private static RECT Inflate(RECT r, int d) => new(r.Left - d, r.Top - d, r.Right + d, r.Bottom + d);
    private static RECT Union(RECT a, RECT b) => new(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _cts.Cancel();
        _toolbar.Dispose();
        _frame.Dispose();
        _overlay.Dispose();
        Closed?.Invoke(this);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using IpDeskCtrl.Core;

namespace IpDeskCtrl.UI
{
    /// <summary>Una finestra di dialogo aperta (finestra vera sul PC, riquadro sopra l'app su Android).</summary>
    public interface IDialogHandle
    {
        void Close();
        event Action? Closed;
    }

    /// <summary>
    /// Come l'interfaccia mostra le sue parti: sul PC ogni collegamento ha la sua finestra; su Android
    /// c'è una sola vista e i collegamenti e i dialoghi si sovrappongono alla schermata principale.
    /// </summary>
    public interface IShell
    {
        TopLevel? Top { get; }
        void OpenViewer(ViewerView v);
        void CloseViewer(ViewerView v);
        void ActivateViewer(ViewerView v);
        void SetViewerTitle(ViewerView v, string title);
        void SetFullScreen(ViewerView v, bool on);
        bool IsFullScreen(ViewerView v);
        IDialogHandle ShowDialog(string title, Control content, double width, bool topmost);
        /// <summary>Riquadro piccolo in un angolo (questo PC è comandato); null dove non serve.</summary>
        IDialogHandle? ShowCorner(Control content);
    }

    public static class Shell
    {
        public static IShell Current { get; set; } = null!;

        // (miglioria di Claude) riquadro «Questo PC è comandato da…»: si trascina dove si vuole e si può ridurre;
        // posizione e riduzione restano per le volte successive (le salva MainView nelle impostazioni)
        public static PixelPoint? CornerPos { get; set; }
        public static Action<PixelPoint>? CornerMoved { get; set; }
        public static bool CornerSmall { get; set; }
        public static Action<bool>? CornerSmallChanged { get; set; }
    }

    // ===================================================================== appunti, uguali ovunque

    /// <summary>Appunti attraverso Avalonia, sempre dal thread dell'interfaccia.</summary>
    public sealed class AvaloniaClipboard : IClipboardBridge
    {
        private readonly Func<TopLevel?> _top;
        public AvaloniaClipboard(Func<TopLevel?> top) { _top = top; }

        private Task<T> Ui<T>(Func<Task<T>> f) => Dispatcher.UIThread.InvokeAsync(f);

        public Task<string?> GetTextAsync() => Ui(async () =>
        {
            var c = _top()?.Clipboard;
            return c == null ? null : await c.GetTextAsync();
        });

        public Task SetTextAsync(string text) => Ui(async () =>
        {
            var c = _top()?.Clipboard;
            if (c != null) await c.SetTextAsync(text);
            return true;
        });

        public Task<List<string>> GetFilesAsync() => Ui(async () =>
        {
            var list = new List<string>();
            var c = _top()?.Clipboard;
            if (c == null) return list;
            try
            {
                var formats = await c.GetFormatsAsync();
                if (formats == null || !formats.Contains(DataFormats.Files)) return list;
                if (await c.GetDataAsync(DataFormats.Files) is IEnumerable<IStorageItem> items)
                    foreach (var i in items)
                        if (i.TryGetLocalPath() is string p) list.Add(p);
            }
            catch { }
            return list;
        });

        // ---------------------------------------------- immagini (miglioria di Claude): Linux «image/png», macOS «public.png»
        private static readonly string[] ImageFormats = { "image/png", "public.png", "PNG" };
        private uint _seq;
        private long _seqAt;

        private async Task<(string? format, bool text)> ImageFormatAsync(IClipboard c)
        {
            var f = await c.GetFormatsAsync();
            if (f == null) return (null, false);
            bool text = f.Contains(DataFormats.Text) || f.Contains("text/plain") || f.Contains("public.utf8-plain-text") || f.Contains("UTF8_STRING");
            foreach (var x in ImageFormats) if (f.Contains(x)) return (x, text);
            return (null, text);
        }

        public Task<uint> SequenceAsync() => Ui(async () =>
        {
            if (Environment.TickCount64 - _seqAt < 2500) return _seq;      // le immagini si leggono al massimo ogni 2,5 s
            _seqAt = Environment.TickCount64;
            var c = _top()?.Clipboard;
            if (c == null) return 0u;
            try
            {
                var (fmt, text) = await ImageFormatAsync(c);
                uint v;
                if (fmt != null && !text && await c.GetDataAsync(fmt) is byte[] b) v = (uint)HashCode.Combine(b.Length, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(b)));
                else v = (uint)((await c.GetTextAsync())?.GetHashCode() ?? 1);
                _seq = v == 0 ? 1 : v;
            }
            catch { }
            return _seq;
        });

        public Task<byte[]?> GetImageAsync() => Ui(async () =>
        {
            var c = _top()?.Clipboard;
            if (c == null) return null;
            try
            {
                var (fmt, text) = await ImageFormatAsync(c);
                if (fmt == null || text) return null;
                return await c.GetDataAsync(fmt) as byte[];
            }
            catch { return null; }
        });

        public Task<bool> SetImageAsync(byte[] png) => Ui(async () =>
        {
            var c = _top()?.Clipboard;
            if (c == null) return false;
            try
            {
                var data = new DataObject();
                data.Set(OperatingSystem.IsMacOS() ? "public.png" : "image/png", png);
                await c.SetDataObjectAsync(data);
                _seqAt = 0;
                return true;
            }
            catch { return false; }
        });

        public Task<bool> SetFilesAsync(List<string> paths) => Ui(async () =>
        {
            var top = _top();
            if (top?.Clipboard == null) return false;
            try
            {
                var items = new List<IStorageItem>();
                foreach (string p in paths)
                {
                    IStorageItem? it = System.IO.Directory.Exists(p)
                        ? await top.StorageProvider.TryGetFolderFromPathAsync(new Uri(p))
                        : await top.StorageProvider.TryGetFileFromPathAsync(new Uri(p));
                    if (it != null) items.Add(it);
                }
                if (items.Count == 0) return false;
                var data = new DataObject();
                data.Set(DataFormats.Files, items);
                await top.Clipboard.SetDataObjectAsync(data);
                return true;
            }
            catch { return false; }
        });
    }

    // ===================================================================== PC: finestre

    public sealed class DesktopShell : IShell
    {
        private readonly Window _main;
        private readonly Dictionary<ViewerView, Window> _windows = new();

        public DesktopShell(Window main) { _main = main; }

        public TopLevel? Top => _main;

        public void OpenViewer(ViewerView v)
        {
            var w = new Window
            {
                Width = 1280, Height = 800, MinWidth = 480, MinHeight = 320,
                Background = Brushes.Black,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = v,
                Title = "IP-DESK-CTRL"
            };
            try { w.Icon = _main.Icon; } catch { }
            _windows[v] = w;
            w.Closed += (_, _) => { _windows.Remove(v); v.OnClosedByShell(); };
            w.Show();
        }

        public void CloseViewer(ViewerView v) { if (_windows.TryGetValue(v, out var w)) w.Close(); }
        public void ActivateViewer(ViewerView v)
        {
            if (!_windows.TryGetValue(v, out var w)) return;
            // (miglioria di Claude) ridotta a icona o su un monitor che non c'è più, Activate() non la mostrava:
            // il clic su «Collegati» sembrava non fare nulla
            try
            {
                if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                if (!w.IsVisible) w.Show();
                if (w.Screens.ScreenFromPoint(w.Position) == null && w.Screens.Primary is { } p)
                    w.Position = new PixelPoint(p.WorkingArea.X + 40, p.WorkingArea.Y + 40);
                w.Activate();
                w.Topmost = true;       // davanti anche quando Windows non le passa il fuoco
                w.Topmost = false;
            }
            catch { try { w.Activate(); } catch { } }
        }
        public void SetViewerTitle(ViewerView v, string title) { if (_windows.TryGetValue(v, out var w)) w.Title = title; }

        public void SetFullScreen(ViewerView v, bool on)
        {
            if (_windows.TryGetValue(v, out var w)) w.WindowState = on ? WindowState.FullScreen : WindowState.Normal;
        }

        public bool IsFullScreen(ViewerView v) => _windows.TryGetValue(v, out var w) && w.WindowState == WindowState.FullScreen;

        private sealed class WinHandle : IDialogHandle
        {
            private readonly Window _w;
            public event Action? Closed;
            public WinHandle(Window w) { _w = w; w.Closed += (_, _) => Closed?.Invoke(); }
            public void Close() => _w.Close();
        }

        public IDialogHandle ShowDialog(string title, Control content, double width, bool topmost)
        {
            var w = new Window
            {
                Title = title, Width = width, SizeToContent = SizeToContent.Height, CanResize = false,
                Topmost = topmost, WindowStartupLocation = topmost ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
                Content = new Border { Padding = new Thickness(22), Child = content },
                FlowDirection = L.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
            };
            var h = new WinHandle(w);
            // con la finestra principale nascosta il dialogo non può averla come proprietaria
            if (topmost || !_main.IsVisible) { w.Show(); w.Activate(); } else w.Show(_main);
            return h;
        }

        public IDialogHandle? ShowCorner(Control content)
        {
            var w = new Window
            {
                Title = L.T("IP-DESK-CTRL · collegamento attivo"), SizeToContent = SizeToContent.WidthAndHeight, CanResize = false,
                Topmost = true, ShowActivated = false, SystemDecorations = SystemDecorations.BorderOnly, Content = content
            };
            w.Opened += (_, _) =>
            {
                // (miglioria di Claude) torna dove l'utente l'ha lasciato, se quel punto è ancora su uno schermo
                var saved = Shell.CornerPos;
                if (saved is PixelPoint p && w.Screens.All.Any(s => s.WorkingArea.Contains(new PixelPoint(p.X + 10, p.Y + 10))))
                {
                    w.Position = p;
                    return;
                }
                var sc = w.Screens.Primary;
                if (sc != null) w.Position = new PixelPoint(sc.WorkingArea.Right - (int)(w.Bounds.Width * sc.Scaling) - 20, sc.WorkingArea.Y + 20);
            };
            // (miglioria di Claude) si trascina tenendo premuto il tasto sinistro in un punto qualsiasi fuori dai pulsanti
            w.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(w).Properties.IsLeftButtonPressed) { try { w.BeginMoveDrag(e); } catch { } }
            };
            var save = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            save.Tick += (_, _) => { save.Stop(); Shell.CornerPos = w.Position; Shell.CornerMoved?.Invoke(w.Position); };
            bool placed = false;
            w.PositionChanged += (_, _) => { if (!placed) { placed = true; return; } save.Stop(); save.Start(); };
            w.Closed += (_, _) => save.Stop();
            var h = new WinHandle(w);
            w.Show();
            return h;
        }
    }

    // ===================================================================== Android: una sola vista

    /// <summary>Radice dell'app su Android: schermata principale, collegamenti aperti sopra, dialoghi in cima.</summary>
    public sealed class SingleViewShell : Grid, IShell
    {
        private readonly Panel _viewers = new() { IsVisible = false };
        private readonly Panel _dialogs = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) };
        private readonly List<ViewerView> _stack = new();

        public SingleViewShell()
        {
            _viewers.Background = Brushes.Black;
            Children.Add(_viewers);
            Children.Add(_dialogs);
        }

        public void SetMain(Control main) => Children.Insert(0, main);

        public TopLevel? Top => TopLevel.GetTopLevel(this);

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            // tasto Indietro di Android: chiude il dialogo, poi il collegamento in primo piano
            var top = TopLevel.GetTopLevel(this);
            if (top != null) top.BackRequested += (_, a) =>
            {
                if (_dialogs.Children.Count > 0 && _dialogs.Children[^1] is Control d && d.Tag is DialogHandle h && h.Cancelable) { h.Close(); a.Handled = true; }
                else if (_stack.Count > 0) { _stack[^1].Disconnect(); a.Handled = true; }
            };
        }

        private void ShowTopViewer()
        {
            _viewers.Children.Clear();
            if (_stack.Count > 0) _viewers.Children.Add(_stack[^1]);
            _viewers.IsVisible = _stack.Count > 0;
            if (_stack.Count == 0) Platform.FullScreen?.Invoke(false);
        }

        public void OpenViewer(ViewerView v) { _stack.Add(v); ShowTopViewer(); }

        public void CloseViewer(ViewerView v)
        {
            if (!_stack.Remove(v)) return;
            ShowTopViewer();
            v.OnClosedByShell();
        }

        public void ActivateViewer(ViewerView v) { if (_stack.Remove(v)) { _stack.Add(v); ShowTopViewer(); } }
        public void SetViewerTitle(ViewerView v, string title) { }

        private bool _full;
        public void SetFullScreen(ViewerView v, bool on) { _full = on; Platform.FullScreen?.Invoke(on); }
        public bool IsFullScreen(ViewerView v) => _full;

        private sealed class DialogHandle : IDialogHandle
        {
            private readonly SingleViewShell _s;
            private readonly Control _c;
            public bool Cancelable;
            public event Action? Closed;
            public DialogHandle(SingleViewShell s, Control c) { _s = s; _c = c; }
            public void Close()
            {
                if (!_s._dialogs.Children.Remove(_c)) return;
                _s._dialogs.IsVisible = _s._dialogs.Children.Count > 0;
                Closed?.Invoke();
            }
        }

        public IDialogHandle ShowDialog(string title, Control content, double width, bool topmost)
        {
            var box = new Border
            {
                Background = Themes.B(Themes.Current.Panel), CornerRadius = new CornerRadius(14), Padding = new Thickness(20),
                Margin = new Thickness(12), MaxWidth = Math.Min(width, 560), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new ScrollViewer { Content = content }
            };
            var h = new DialogHandle(this, box) { Cancelable = !topmost };
            box.Tag = h;
            _dialogs.Children.Add(box);
            _dialogs.IsVisible = true;
            return h;
        }

        public IDialogHandle? ShowCorner(Control content) => null;   // su Android c'è la notifica e il riquadro nella schermata principale
    }
}

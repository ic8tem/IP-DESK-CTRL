using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using IpDeskCtrl.Core;
using IpDeskCtrl.Input;
using IpDeskCtrl.Net;
using IpDeskCtrl.Screen;

namespace IpDeskCtrl.UI
{
    /// <summary>
    /// Vista di un altro PC (finestra sul PC, schermata intera su Android). In alto al centro c'è la plancia di
    /// comando: finestra / schermo intero, zoom in percentuale o adattato, monitor, qualità, audio, tastiera
    /// (telefono), tasti speciali, file, disconnessione. A schermo intero la plancia si riduce a una linguetta.
    /// I file trascinati sopra la vista vanno al PC remoto e vengono incollati dove sono stati lasciati.
    /// </summary>
    public sealed class ViewerView : UserControl
    {
        private static readonly int[] Zooms = { 0, 25, 50, 75, 100, 125, 150, 200 };
        private const string Sentinel = "  ";

        private readonly Peer _peer;
        private readonly string _number;
        private string _alias;
        private ViewerSession? _session;
        private CancellationTokenSource _cts = new();
        private bool _ended;
        private CancellationTokenSource? _rebootCts;     // attesa del PC remoto dopo il riavvio
        private readonly Button _radio = new() { Content = L.T("Radio (IP-TRX-CTRL)") };

        private readonly RemoteView _view = new();
        private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly Panel _viewHost = new();
        private readonly Border _toolbar = new();
        private readonly Border _tab = new();
        private readonly Border _overlay = new();
        private readonly TextBlock _overlayTitle = new() { FontSize = 20, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        private readonly TextBlock _overlayText = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 520 };
        private readonly StackPanel _overlayButtons = new() { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        private readonly Border _note = new() { IsVisible = false };
        private readonly TextBlock _noteText = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, MaxWidth = 700 };
        private readonly Button _noteAction = new() { IsVisible = false, Margin = new Thickness(0, 6, 0, 0) };
        private Action? _noteActionFn;
        private readonly MenuItem _installSvcItem = new() { IsVisible = false };
        private readonly MenuItem _adminMenu = new() { Header = L.T("Avvia come amministratore"), IsVisible = false };
        private bool _uacNoteShown;
        private DateTime _rebootAskedAt;
        private readonly Button _noteOpen = new() { Content = L.T("Apri cartella"), IsVisible = false, Margin = new Thickness(0, 6, 0, 0) };
        private readonly Border _transfer = new() { IsVisible = false };
        private readonly TextBlock _transferText = new() { Foreground = Brushes.White, FontSize = 12, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 };
        private readonly ProgressBar _transferBar = new() { Width = 300, Minimum = 0, Maximum = 100 };

        private readonly Button _fullBtn = new();
        private readonly ComboBox _zoom = new() { MinWidth = 100 };
        private readonly ComboBox _monitor = new() { MinWidth = 140, MaxWidth = 260, IsVisible = false };   // visibile quando arrivano i monitor
        // (miglioria di Claude) altri monitor dello stesso PC remoto in finestre separate
        private readonly Button _moreMon = new() { Content = "⧉", IsVisible = false };
        /// <summary>Monitor da mostrare appena collegati (finestra aperta con «Altro schermo in una nuova finestra»).</summary>
        public int StartMonitor { get; init; } = int.MinValue;
        private bool _startMonitorDone;
        /// <summary>Chiesta un'altra finestra per il monitor indicato dello stesso PC.</summary>
        public event Action<int>? ExtraWindowRequested;
        private Control? _windowsMenuAt;   // (miglioria di Claude) dove mostrare l'elenco dei programmi del PC remoto

        private void ShowRemoteWindows(List<(long Handle, string Title, string App)> list)
        {
            var at = _windowsMenuAt ?? this;
            var fl = new MenuFlyout();
            if (list.Count == 0) fl.Items.Add(new MenuItem { Header = L.T("Nessun programma aperto sul PC remoto"), IsEnabled = false });
            foreach (var w in list.Take(40))
            {
                long h = w.Handle;
                string title = w.Title.Length > 70 ? w.Title[..67] + "…" : w.Title;
                var mi = new MenuItem { Header = w.App.Length > 0 ? $"{title}  ({w.App})" : title };
                mi.Click += (_, _) =>
                {
                    _session?.MoveWindowToVirtual(h);
                    ShowNote(L.T("Creo un monitor virtuale e ci sposto il programma: lo schermo del PC remoto si riorganizza per qualche secondo…"));
                };
                fl.Items.Add(mi);
            }
            fl.ShowAt(at);
        }
        /// <summary>Finestra in più per un altro monitor: niente audio, che c'è già nella prima.</summary>
        public bool IsExtraWindow => StartMonitor != int.MinValue;
        private readonly ComboBox _quality = new() { MinWidth = 120 };
        private readonly ToggleButton _audio = new() { Content = L.T("Audio") };
        private readonly ToggleButton _mic = new() { Content = L.T("Microfono") };
        private readonly ComboBox _codec = new() { MinWidth = 120 };
        private static readonly string[] CodecKeys = { "auto", "h264", "hevc", "av1", "jpeg" };
        private static readonly string[] CodecLabels = { L.T("Video automatico"), "H.264", "H.265", "AV1", L.T("Riquadri JPEG") };
        private readonly Button _tunnelBtn = new() { Content = L.T("Tunnel ▾") };
        private readonly ToggleButton _fitRes = new() { Content = L.T("Risoluzione adatta") };
        private readonly DispatcherTimer _resizeTimer = new() { Interval = TimeSpan.FromSeconds(1.2) };
        private readonly DispatcherTimer _visibleTimer = new() { Interval = TimeSpan.FromSeconds(1) };
        private (int w, int h) _lastResize;

        // pannello scorciatoie (pressione lunga o tocco)
        private readonly Border _panel = new() { IsVisible = false };
        private readonly StackPanel _panelKeys = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
        private readonly ScrollViewer _panelScroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        private int _panelIndex, _panelStart;
        private bool _panelHold, _panelCancel;
        private static int _panelLast;
        private readonly Button _files = new() { Content = L.T("File ▾") };
        private readonly Button _chatBtn = new() { Content = L.T("Chat") };
        private readonly ToggleButton _clipBtn = new() { Content = L.T("Appunti"), IsChecked = true };   // (miglioria di Claude)
        private ChatPanel? _chat;
        private readonly Button _recBtn = new() { Content = "⏺" };
        private readonly ToggleButton _drawBtn = new() { Content = "✎" };
        private IpDeskCtrl.Screen.SessionRecorder? _rec;
        private int _chatUnread;
        private readonly TextBlock _stats = new() { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gainsboro, MinWidth = 150 };

        // tastiera del telefono
        private readonly TextBox _kbd = new() { Width = 2, Height = 2, Opacity = 0.01, Text = Sentinel, AcceptsReturn = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly Border _keysBar = new() { IsVisible = false };
        private readonly ToggleButton _ctrl = new() { Content = L.T("Ctrl") }, _alt = new() { Content = L.T("Alt") }, _win = new() { Content = L.T("Win") }, _shift = new() { Content = L.T("Maiusc") };
        private bool _kbdBusy;

        private bool _toolbarPinned;                     // la plancia è sempre a scomparsa
        private WrapPanel? _bar;
        private Button? _hideBtn;
        private string _dock = "sopra";

        /// <summary>Cambiata la posizione della plancia nelle impostazioni: le finestre aperte si adeguano.</summary>
        public static event Action? DockChanged;
        public static void RaiseDockChanged() => DockChanged?.Invoke();
        private bool _updatingMonitors;
        private int _framePosted;
        private DateTime _hideToolbarAt = DateTime.UtcNow.AddSeconds(6);   // all'inizio si vede, poi si nasconde
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

        // ---- file negli appunti, nei due versi, come con il testo
        /// <summary>Oltre questa dimensione i file copiati sul PC remoto non arrivano da soli: si prendono dal menu File.</summary>
        private const long AutoFetchMax = 2L << 30;
        private Task<string?>? _dropPlace;     // trascinamento portato fuori dalla finestra: dove viene lasciato (Windows)
        private long _dropPlaceAt;
        private List<string> _localClipFiles = new();
        private bool _clipErrLogged;      // file negli appunti di questo PC (letti ogni 1,5 s)
        private List<string> _exchangedFiles = new();      // ultimi file passati da un PC all'altro: non si rimandano
        private bool _clipPolling;
        private DateTime _sessionStartedAt = DateTime.UtcNow;   // (miglioria di Claude)
        private bool _remoteFilesSeen;                     // il primo annuncio (file già copiati prima di collegarsi) non si scarica da solo
        private DateTime _nextClipPoll;

        public event Action? HistoryChanged;
        /// <summary>La vista è stata chiusa (finestra chiusa o Disconnetti).</summary>
        public event Action? Ended;

        public ViewerView(Peer peer, string number, string alias)
        {
            FlowDirection = L.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;   // arabo, ebraico, urdu
            _peer = peer;
            _number = number;
            _alias = alias;
            Background = Brushes.Black;
            _view.ShowRemoteCursor = peer.S.ShowRemoteCursor;
            _view.FullScreenToggleRequested += ToggleFullScreen;
            // (miglioria di Claude) tornando sulla finestra del visore dopo aver copiato altrove, il testo parte subito
            _view.GotFocus += (_, _) => { var s = _session; if (s != null && s.State == AcceptState.Accepted) _ = s.PushClipboardNowAsync("ritorno sulla finestra"); };
            peer.S.TouchInput.Normalize();
            _view.Touch = peer.S.TouchInput;
            _view.ActionRequested += OnTouchAction;
            _view.PanelHoldStarted += () => OpenPanel(true);
            _view.PanelHoldMoved += PanelMove;
            _view.PanelHoldEnded += PanelRelease;
            _resizeTimer.Tick += (_, _) => { _resizeTimer.Stop(); SendResize(); };
            // finestra ridotta a icona o nascosta: il PC remoto va in pausa (un fotogramma al secondo)
            _visibleTimer.Tick += (_, _) =>
            {
                bool vis = TopLevel.GetTopLevel(this) is not Window w || (w.IsVisible && w.WindowState != WindowState.Minimized);
                _session?.SetVisible(vis);
                IdleCheck();
            };
            // (miglioria di Claude) ogni mouse, tocco o tasto conta come attività
            AddHandler(PointerMovedEvent, (_, _) => OnLocalInput(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            AddHandler(PointerPressedEvent, (_, _) => OnLocalInput(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            AddHandler(PointerWheelChangedEvent, (_, _) => OnLocalInput(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            AddHandler(KeyDownEvent, (_, _) => OnLocalInput(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
            _visibleTimer.Start();
            _viewHost.SizeChanged += (_, _) => { if (_fitRes.IsChecked == true) { _resizeTimer.Stop(); _resizeTimer.Start(); } };
            Content = Build();
            SetZoom(peer.S.ZoomPercent);
            _timer.Tick += (_, _) => { Tick(); PollLocalClipFiles(); UpdateViewSize(); };
            _view.PasteFilter = PasteLocalFiles;
            PointerMoved += (_, e) =>
            {
                if (!_toolbar.IsVisible && AtDockEdge(e.GetPosition(this))) ShowToolbar(true);
            };
        }

        public void Start()
        {
            RefreshTitle();
            _timer.Start();
            _ = ConnectAsync();
        }

        /// <summary>Chiusura dall'utente (pulsante Disconnetti, tasto Indietro): chiude il collegamento e la vista.</summary>
        /// <summary>Questo dispositivo si aggiorna: il PC remoto lo lascerà rientrare senza conferma.</summary>
        public void PrepareUpdate() => _session?.PrepareUpdate();

        public void Disconnect()
        {
            StopRecording();
            _visibleTimer.Stop();
            _rebootCts?.Cancel();
            _cts.Cancel();
            _session?.Close(L.T("chiuso dall'altro PC"));
            Shell.Current.CloseViewer(this);
        }

        /// <summary>La shell ha tolto la vista (finestra chiusa).</summary>
        public void OnClosedByShell()
        {
            if (_ended) return;
            _ended = true;
            _timer.Stop();
            _visibleTimer.Stop();
            _rebootCts?.Cancel();
            _cts.Cancel();
            _session?.Close(L.T("finestra chiusa sull'altro PC"));
            Ended?.Invoke();
        }

        public void RefreshTitle()
        {
            _alias = _peer.S.Find(_number)?.Alias ?? _alias;
            Shell.Current.SetViewerTitle(this, (_alias.Length > 0 ? _alias + " · " : "") + Identity.Format(_number) + L.T(" · IP-DESK-CTRL"));
        }

        // =================================================================== costruzione

        protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            // telefono o tablet che guarda un altro PC: lo schermo non si spegne (in standby il collegamento cade)
            if (!_awake) { _awake = true; Platform.KeepAwake?.Invoke(true); Platform.NetworkChanged += OnNetworkChanged; }
            var top = TopLevel.GetTopLevel(this);
            if (top != null && !Platform.IsMobile)
                Dispatcher.UIThread.Post(() => NativeDrop.Attach(top, (paths, pt) => OnNativeDrop(paths, pt)), DispatcherPriority.Background);
        }

        private bool _awake;

        protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            if (_awake) { _awake = false; Platform.KeepAwake?.Invoke(false); Platform.NetworkChanged -= OnNetworkChanged; }
        }

        /// <summary>Cambio di rete (telefono da Wi-Fi a dati mobili e simili): se il collegamento non risponde più, si ricollega subito.</summary>
        private void OnNetworkChanged() => Dispatcher.UIThread.Post(() =>
        {
            var s = _session;
            if (s != null && s.State == AcceptState.Accepted) _ = s.CheckAfterNetworkChangeAsync();
        });

        private Control Build()
        {
            var grid = new Grid();
            _viewHost.Children.Add(_view);
            grid.Children.Add(_viewHost);

            // trascinare file sulla vista = mandarli al PC remoto, dove sono stati lasciati.
            // Il bersaglio è tutta la finestra (sfondo trasparente = colpibile ovunque): prima lo era solo l'immagine,
            // e sopra le bande nere ai lati, o sopra avvisi e plancia, il trascinamento veniva rifiutato.
            grid.Background = Brushes.Transparent;
            DragDrop.SetAllowDrop(grid, true);
            DragDrop.SetAllowDrop(_view, true);
            grid.AddHandler(DragDrop.DragEnterEvent, (_, e) =>
            {
                // nel registro anche l'inizio: se manca, Windows non ha nemmeno consegnato il trascinamento al programma
                bool files = e.Data.Contains(DataFormats.Files);
                SessionLog.Write(files ? "FILE trascinamento iniziato sopra la finestra del visore" : "FILE trascinamento sopra il visore, ma non sono file (ignorato)");
            });
            grid.AddHandler(DragDrop.DragLeaveEvent, (_, _) => SessionLog.Write("FILE trascinamento uscito dalla finestra senza rilasciare"));
            grid.AddHandler(DragDrop.DragOverEvent, (_, e) => { e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None; });
            grid.AddHandler(DragDrop.DropEvent, (_, e) => OnDrop(e));

            // ---- plancia di comando, in alto al centro
            _fullBtn.Content = L.T("Schermo intero");
            _fullBtn.Click += (_, _) => ToggleFullScreen();

            _zoom.ItemsSource = Zooms.Select(z => z == 0 ? L.T("Adatta") : z + " %").ToList();
            _zoom.SelectionChanged += (_, _) => { if (_zoom.SelectedIndex >= 0) SetZoom(Zooms[_zoom.SelectedIndex], fromCombo: true); };
            var minus = Small("−", L.T("Riduci"));
            minus.Click += (_, _) => StepZoom(-1);
            var plus = Small("+", L.T("Ingrandisci"));
            plus.Click += (_, _) => StepZoom(+1);

            _monitor.SelectionChanged += (_, _) =>
            {
                if (_updatingMonitors || _session == null || _monitor.SelectedIndex < 0) return;
                int n = _session.Monitors.Count;
                _session.SelectMonitor(_monitor.SelectedIndex >= n ? -1 : _monitor.SelectedIndex);
            };
            ToolTip.SetTip(_monitor, L.T("Quale schermo del PC remoto vedere"));
            ToolTip.SetTip(_moreMon, L.T("Apri un altro schermo del PC remoto in una nuova finestra"));
            _moreMon.Click += (_, _) =>
            {
                var s = _session;
                if (s == null || s.Monitors.Count < 2) return;
                var fl = new MenuFlyout();
                for (int i = 0; i < s.Monitors.Count; i++)
                {
                    if (i == s.SelectedMonitor) continue;
                    int m = i;
                    var mi = new MenuItem { Header = L.F("{0} in una nuova finestra", s.Monitors[i].Label(i)) };
                    mi.Click += (_, _) => ExtraWindowRequested?.Invoke(m);
                    fl.Items.Add(mi);
                }
                fl.ShowAt(_moreMon);
            };

            _quality.ItemsSource = Quality.Names.Select(n => L.T(n)).ToList();
            _quality.SelectedIndex = Math.Max(0, Array.IndexOf(Quality.Keys, _peer.S.Quality));
            _quality.SelectionChanged += (_, _) =>
            {
                if (_quality.SelectedIndex < 0) return;
                _peer.S.Quality = Quality.Keys[_quality.SelectedIndex];
                _peer.S.Save();
                _session?.SetQuality(_peer.S.Quality);
            };
            ToolTip.SetTip(_quality, L.T("Automatica: si adatta alla velocità della connessione"));

            _audio.IsChecked = _peer.S.PlayAudio;
            _audio.IsCheckedChanged += (_, _) => _session?.SetAudio(_audio.IsChecked == true);
            ToolTip.SetTip(_audio, L.T("Ascolta l'audio del PC remoto"));

            _mic.IsChecked = false;
            _mic.IsVisible = false;
            _mic.IsCheckedChanged += (_, _) => ToggleMic();
            ToolTip.SetTip(_mic, L.T("Manda il microfono di qui al PC remoto (per parlare nei suoi programmi, anche con la radio)"));

            _fitRes.IsVisible = false;
            _fitRes.IsCheckedChanged += (_, _) =>
            {
                if (_peer.S.FitResolution != (_fitRes.IsChecked == true)) { _peer.S.FitResolution = _fitRes.IsChecked == true; _peer.S.Save(); }
                if (_fitRes.IsChecked == true) SendResize();
                else { _lastResize = (0, 0); _session?.RequestResize(0, 0); }
            };
            ToolTip.SetTip(_fitRes, L.T("Il PC remoto passa alla risoluzione più adatta a questa finestra (a fine collegamento torna com'era)"));

            _codec.ItemsSource = CodecLabels;
            _codec.SelectedIndex = Math.Max(0, Array.IndexOf(CodecKeys, _peer.S.VideoCodec));
            _codec.IsVisible = false;
            _codec.SelectionChanged += (_, _) =>
            {
                if (_codec.SelectedIndex < 0) return;
                _peer.S.VideoCodec = CodecKeys[_codec.SelectedIndex];
                _peer.S.Save();
                _session?.SetCodec(_peer.S.VideoCodec);
            };
            ToolTip.SetTip(_codec, L.T("Video compresso (H.264, H.265, AV1 con ffmpeg, meglio se con la scheda video) oppure riquadri JPEG. Automatico: il migliore che hanno tutti e due i PC."));

            _tunnelBtn.IsVisible = false;
            _tunnelBtn.Click += (_, _) => ShowTunnels();
            ToolTip.SetTip(_tunnelBtn, L.T("Tunnel di porte: rigctld, flrig, l'interfaccia web della radio… del PC remoto raggiungibili da qui"));

            var gestures = Small(L.T("Gesti"), L.T("Tocco e gesti: modo del dito, gesti, velocità, barra dei tasti"));
            gestures.IsVisible = Platform.IsMobile;
            gestures.Click += (_, _) => TouchDialog.Show(_peer.S, RebuildKeysBar);

            var keys = new Button { Content = L.T("Tasti ▾") };
            var menu = new MenuFlyout();
            void Item(string text, params int[] combo)
            {
                var mi = new MenuItem { Header = text };
                mi.Click += (_, _) => { _session?.Combo(combo); _view.Focus(); };
                menu.Items.Add(mi);
            }
            Item(L.T("Ctrl+Alt+Canc"), KeyMap.LeftCtrl, KeyMap.LeftAlt, KeyMap.Delete);
            Item(L.T("Alt+Tab"), KeyMap.LeftAlt, KeyMap.Tab);
            Item(L.T("Tasto Windows / Cmd"), KeyMap.LeftMeta);
            Item(L.T("Alt+F4"), KeyMap.LeftAlt, KeyMap.F4);
            Item(L.T("Ctrl+C"), KeyMap.LeftCtrl, 46);
            Item(L.T("Ctrl+V"), KeyMap.LeftCtrl, 47);
            // (miglioria di Claude) scrive sul PC remoto, come da tastiera, il testo copiato qui: va anche dove gli
            // appunti non arrivano (finestre da amministratore, schermata di accesso, campi che bloccano l'incolla)
            var typeClip = new MenuItem { Header = L.T("Scrivi lì il testo copiato qui") };
            typeClip.Click += async (_, _) =>
            {
                var s = _session;
                string? t = null;
                try { var cb = TopLevel.GetTopLevel(this)?.Clipboard; if (cb != null) t = await cb.GetTextAsync(); } catch { }
                if (s == null || string.IsNullOrEmpty(t)) { ShowNote(L.T("Negli appunti di questo PC non c'è testo.")); return; }
                if (t.Length > 20000) { ShowNote(L.T("Testo troppo lungo da scrivere (oltre 20000 caratteri): usa Ctrl+V.")); return; }
                s.Text(t.Replace("\r\n", "\n"));
                _view.Focus();
            };
            menu.Items.Add(typeClip);
            Item(L.T("Stamp"), KeyMap.PrintScreen);
            Item(L.T("Esc"), KeyMap.Escape);
            menu.Items.Add(new Separator());
            void Vol(string text, int action)
            {
                var mi = new MenuItem { Header = text };
                mi.Click += (_, _) => { _session?.Volume(action); _view.Focus(); };
                menu.Items.Add(mi);
            }
            Vol(L.T("Volume del PC remoto +"), VolumeControl.Up);
            Vol(L.T("Volume del PC remoto −"), VolumeControl.Down);
            Vol(L.T("Volume del PC remoto: muto sì/no"), VolumeControl.Mute);
            // (miglioria di Claude) altro monitor in una nuova finestra anche dal menu Tasti
            var monItem = new MenuItem { Header = L.T("Apri un altro schermo del PC remoto in una nuova finestra") };
            monItem.Click += (_, _) => _moreMon.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            menu.Opening += (_, _) => monItem.IsVisible = _moreMon.IsVisible;
            menu.Items.Add(monItem);
            // (miglioria di Claude) monitor virtuali del PC remoto (driver Virtual Display Driver)
            var vAdd = new MenuItem();
            var vDel = new MenuItem();
            vAdd.Click += (_, _) => { var s = _session; if (s != null && s.VirtualCount >= 0) { s.SetVirtualCount(s.VirtualCount + 1); ShowNote(L.T("Aggiungo un monitor virtuale: lo schermo del PC remoto si riorganizza per qualche secondo…")); } };
            vDel.Click += (_, _) => { var s = _session; if (s != null && s.VirtualCount >= 1) { s.SetVirtualCount(s.VirtualCount - 1); ShowNote(L.T("Tolgo un monitor virtuale: lo schermo del PC remoto si riorganizza per qualche secondo…")); } };
            menu.Opening += (_, _) =>
            {
                var s = _session;
                bool ok = s != null && s.VirtualCount >= 0 && s.InputAllowed;
                vAdd.IsVisible = ok && s!.VirtualCount < 8;
                vDel.IsVisible = ok && s!.VirtualCount >= 1;
                if (ok)
                {
                    vAdd.Header = L.F("Aggiungi un monitor virtuale (ora {0})", s!.VirtualCount);
                    vDel.Header = L.F("Togli un monitor virtuale (ora {0})", s.VirtualCount);
                }
            };
            menu.Items.Add(vAdd);
            menu.Items.Add(vDel);
            // (miglioria di Claude) un programma del PC remoto su un monitor virtuale nuovo, aperto in una nuova finestra
            var vMove = new MenuItem { Header = L.T("Sposta un programma su un nuovo monitor virtuale…") };
            vMove.Click += (_, _) => { _session?.RequestWindows(); _windowsMenuAt = keys; };
            menu.Opening += (_, _) =>
            {
                var s = _session;
                vMove.IsVisible = s != null && s.VirtualCount >= 0 && s.VirtualCount < 8 && s.InputAllowed && s.PeerHas("vddmove");
            };
            menu.Items.Add(vMove);
            var panelItem = new MenuItem { Header = L.T("Pannello scorciatoie") };
            panelItem.Click += (_, _) => OpenPanel(false);
            menu.Items.Add(panelItem);
            menu.Items.Add(new Separator());
            _installSvcItem.Click += (_, _) => AskInstallService();
            menu.Items.Add(_installSvcItem);
            void Admin(string text, string what)
            {
                var mi = new MenuItem { Header = text };
                mi.Click += (_, _) => { _session?.RunAdmin(what); _view.Focus(); };
                _adminMenu.Items.Add(mi);
            }
            Admin(L.T("Prompt dei comandi"), "cmd");
            Admin("PowerShell", "powershell");
            Admin(L.T("Gestione attività"), "taskmgr");
            Admin(L.T("Editor del Registro di sistema"), "regedit");
            Admin(L.T("Servizi"), "services");
            Admin(L.T("Gestione computer"), "compmgmt");
            Admin(L.T("Gestione dispositivi"), "devmgmt");
            ToolTip.SetTip(_adminMenu, L.T("Si apre sul PC remoto già da amministratore, senza la richiesta UAC. Lo permette chi è al PC remoto nelle sue Impostazioni."));
            menu.Items.Add(_adminMenu);
            var reboot = new MenuItem { Header = L.T("Riavvia il PC remoto…") };
            reboot.Click += (_, _) => AskReboot();
            menu.Items.Add(reboot);
            keys.Flyout = menu;
            ToolTip.SetTip(keys, L.T("Combinazioni che il tuo sistema non lascerebbe passare. Ctrl+Alt+Canc su Windows richiede il servizio «accesso completo» sul PC remoto."));

            _chatBtn.Click += (_, _) => ToggleChat(_chat?.IsVisible != true);
            ToolTip.SetTip(_chatBtn, L.T("Scrivi a chi è davanti al PC remoto: gli si apre una finestra di chat."));

            ToolTip.SetTip(_drawBtn, L.T("Lavagna: disegna sullo schermo del PC remoto per indicare qualcosa (tratti rossi). Clic destro per cancellare. Premi di nuovo per tornare a comandare."));
            _view.DrawChunk += (op, pts) => _session?.SendDraw(op, pts);
            _view.DragOutRequested += () =>
            {
                var s = _session;
                if (s == null) return;
                SessionLog.Write("TRASCINAMENTO portato fuori dalla finestra del PC remoto: chiedo i file trascinati");
                s.DragOut();
                // dove viene lasciato su questo PC: Scrivania o cartella di Esplora file → i file vanno lì
                // (miglioria di Claude) su macOS e Linux non si sa su quale cartella viene lasciato: sempre sulla Scrivania
                _dropPlace = OperatingSystem.IsWindows() ? DropPlace.WatchAsync() : Platform.IsMobile ? null : Task.FromResult<string?>(DesktopFolder());
                _dropPlaceAt = Environment.TickCount64;
                ShowNote(OperatingSystem.IsWindows()
                    ? L.T("Trascinamento dal PC remoto: lascialo sulla Scrivania o in una cartella, i file arrivano lì…")
                    : Platform.IsMobile ? L.T("Trascinamento dal PC remoto: se erano file, arrivano qui in Scaricati e negli appunti (incollali con Ctrl+V)…")
                    : L.T("Trascinamento dal PC remoto: se erano file, arrivano sulla Scrivania di questo PC…"));
            };
            _drawBtn.IsCheckedChanged += (_, _) => SetDrawMode(_drawBtn.IsChecked == true);

            _recBtn.IsVisible = !Platform.IsMobile;
            ToolTip.SetTip(_recBtn, L.T("Registra la sessione in un video MP4 (cartella Video\\IP-DESK-CTRL). Serve ffmpeg."));
            _recBtn.Click += (_, _) => ToggleRecording();

            // (miglioria di Claude) appunti condivisi o no, ricordato per ogni PC
            ToolTip.SetTip(_clipBtn, L.T("Appunti condivisi con il PC remoto: il testo, le immagini e i file copiati passano da soli. Spento, non passa niente da solo (i file li mandi sempre con «File» o trascinandoli)."));
            _clipBtn.IsCheckedChanged += (_, _) =>
            {
                bool on = _clipBtn.IsChecked == true;
                var s = _session;
                var off = _peer.S.ClipShareOff;
                if (on ? off.Remove(_number) : (!off.Contains(_number) && AddTrue(off, _number))) _peer.S.Save();
                if (s == null || s.ClipShare == on) return;
                s.SetClipShare(on);
                ShowNote(on ? L.T("Appunti condivisi con il PC remoto.") : L.T("Appunti non condivisi: testo, immagini e file copiati non passano più da soli."));
            };
            static bool AddTrue(List<string> l, string v) { l.Add(v); return true; }

            _files.Click += (_, _) => ShowFilesMenu();
            ToolTip.SetTip(_files, L.T("Manda file al PC remoto o prendi quelli copiati lì. Puoi anche trascinarli sulla finestra."));

            var keyboard = new Button { Content = L.T("Tastiera") };
            keyboard.Click += (_, _) => ToggleKeyboard();
            keyboard.IsVisible = Platform.IsMobile;

            _radio.IsVisible = false;
            ToolTip.SetTip(_radio, L.T("Avvia IP-TRX-CTRL sul PC remoto e, se c'è, anche su questo"));
            _radio.Click += (_, _) =>
            {
                var s = _session;
                if (s == null) return;
                s.StartTrx();
                if (Platform.IsMobile || !TrxCtrl.Installed) ShowNote(L.T("Chiesto l'avvio di IP-TRX-CTRL sul PC remoto."));
                else
                {
                    string err = TrxCtrl.Launch();
                    ShowNote(err.Length == 0 ? L.T("IP-TRX-CTRL avviato sul PC remoto e su questo.") : L.T("IP-TRX-CTRL chiesto sul PC remoto; su questo: ") + err);
                }
            };

            var refresh = Small("⟳", L.T("Aggiorna l'immagine"));
            refresh.Click += (_, _) => _session?.Refresh();
            var close = new Button { Content = L.T("Disconnetti") };
            close.Classes.Add("accent");
            close.Click += (_, _) => Disconnect();
            var hide = Small("▲", L.T("Nascondi la plancia"));
            hide.Click += (_, _) => { _toolbarPinned = false; ShowToolbar(false); };
            _hideBtn = hide;

            var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            _bar = bar;
            foreach (var c in new Control[] { _fullBtn, minus, _zoom, plus, _monitor, _moreMon, _quality, _codec, _fitRes, _audio, _mic, keyboard, gestures, keys, _files, _clipBtn, _chatBtn, _drawBtn, _recBtn, _tunnelBtn, _radio, refresh, _stats, close, hide })
            {
                c.VerticalAlignment = VerticalAlignment.Center;
                c.Margin = new Thickness(3);
                bar.Children.Add(c);
            }
            _stats.IsVisible = !Platform.IsMobile;
            // telefono: la plancia sta su una riga sola che scorre col dito, invece di occupare mezzo schermo
            _toolbar.Child = Platform.IsMobile
                ? new ScrollViewer
                {
                    Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { } },
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                }
                : bar;
            if (Platform.IsMobile && _toolbar.Child is ScrollViewer sv && sv.Content is StackPanel row)
            {
                var barItems = bar.Children.ToList();
                bar.Children.Clear();
                foreach (var c in barItems) row.Children.Add(c);
                _toolbar.HorizontalAlignment = HorizontalAlignment.Stretch;
            }
            _toolbar.Background = new SolidColorBrush(Color.FromArgb(225, 24, 28, 36));
            _toolbar.BorderBrush = new SolidColorBrush(Color.FromArgb(255, 70, 80, 96));
            _toolbar.BorderThickness = new Thickness(1, 0, 1, 1);
            _toolbar.CornerRadius = new CornerRadius(0, 0, 12, 12);
            _toolbar.Padding = new Thickness(8, 4);
            _toolbar.HorizontalAlignment = HorizontalAlignment.Center;
            _toolbar.VerticalAlignment = VerticalAlignment.Top;
            _toolbar.PointerEntered += (_, _) => _hideToolbarAt = DateTime.MaxValue;
            _toolbar.PointerExited += (_, _) => _hideToolbarAt = DateTime.UtcNow.AddSeconds(1.5);
            grid.Children.Add(_toolbar);

            // linguetta quando la plancia è nascosta
            _tab.Child = new TextBlock { Text = "▼  " + Identity.Format(_number), Foreground = Brushes.White, FontSize = 12 };
            _tab.Background = new SolidColorBrush(Color.FromArgb(200, 24, 28, 36));
            _tab.CornerRadius = new CornerRadius(0, 0, 8, 8);
            _tab.Padding = new Thickness(14, Platform.IsMobile ? 8 : 2, 14, Platform.IsMobile ? 8 : 4);
            _tab.HorizontalAlignment = HorizontalAlignment.Center;
            _tab.VerticalAlignment = VerticalAlignment.Top;
            _tab.IsVisible = false;
            _tab.Cursor = new Cursor(StandardCursorType.Hand);
            _tab.PointerEntered += (_, _) => { if (!Platform.IsMobile) ShowToolbar(true); };
            _tab.PointerPressed += (_, _) => ShowToolbar(true);
            grid.Children.Add(_tab);
            ApplyDock();
            DockChanged += OnDockChanged;
            DetachedFromVisualTree += (_, _) => DockChanged -= OnDockChanged;

            // ---- barra dei tasti speciali sopra la tastiera del telefono
            grid.Children.Add(_kbd);
            BuildKeysBar();
            grid.Children.Add(_keysBar);

            // ---- pannello scorciatoie
            BuildPanel();
            grid.Children.Add(_panel);

            // ---- chat
            _chat = new ChatPanel(Identity.Format(_number), t => _session?.SendChat(t), true)
            {
                Width = Platform.IsMobile ? double.NaN : 340,
                Margin = new Thickness(12, 60, 12, 12),
                HorizontalAlignment = Platform.IsMobile ? HorizontalAlignment.Stretch : HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                MaxHeight = 520,
                IsVisible = false,
            };
            _chat.CloseRequested += () => ToggleChat(false);
            grid.Children.Add(_chat);

            // ---- trasferimento di file
            _transfer.Child = new StackPanel { Spacing = 4, Children = { _transferText, _transferBar } };
            _transfer.Background = new SolidColorBrush(Color.FromArgb(220, 24, 28, 36));
            _transfer.CornerRadius = new CornerRadius(8);
            _transfer.Padding = new Thickness(12, 8);
            _transfer.Margin = new Thickness(16);
            _transfer.HorizontalAlignment = HorizontalAlignment.Left;
            _transfer.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(_transfer);

            // ---- avvisi del PC remoto (permessi, Wayland…) e file ricevuti
            _noteOpen.Click += (_, _) => MainView.OpenPath(_noteFolder ?? Platform.Received);
            _noteAction.Click += (_, _) => _noteActionFn?.Invoke();
            _note.Child = new StackPanel { Children = { _noteText, _noteOpen, _noteAction } };
            _note.Background = new SolidColorBrush(Color.FromArgb(220, 120, 60, 0));
            _note.CornerRadius = new CornerRadius(8);
            _note.Padding = new Thickness(12, 8);
            _note.Margin = new Thickness(0, 0, 0, 16);
            _note.HorizontalAlignment = HorizontalAlignment.Center;
            _note.VerticalAlignment = VerticalAlignment.Bottom;
            _note.PointerPressed += (_, _) => _note.IsVisible = false;
            grid.Children.Add(_note);

            // ---- pannello di collegamento / errori
            _overlay.Child = new Border
            {
                Background = Themes.B(Themes.Current.Panel),
                BorderBrush = Themes.B(Themes.Current.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(28),
                Margin = new Thickness(12),
                MaxWidth = 760,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel { Spacing = 14, Children = { _overlayTitle, _overlayText, BuildTrace(), _overlayButtons } }
            };
            grid.Children.Add(_overlay);
            return grid;
        }

        private static Button Small(string text, string tip)
        {
            var b = new Button { Content = text, MinWidth = 38, Padding = new Thickness(8, 4) };
            ToolTip.SetTip(b, tip);
            return b;
        }

        private string? _noteFolder;

        private void ShowNote(string text, bool openFolder = false, string? folder = null)
        {
            _noteFolder = folder;
            _noteAction.IsVisible = false;
            _noteActionFn = null;
            _uacNoteShown = false;
            _noteText.Text = text;
            _noteOpen.IsVisible = openFolder && !Platform.IsMobile;
            _note.IsVisible = text.Length > 0;
        }

        // =================================================================== zoom e schermo intero

        private void SetZoom(int z, bool fromCombo = false)
        {
            _view.Zoom = z;
            _viewHost.Children.Clear();
            _scroll.Content = null;
            if (z == 0) _viewHost.Children.Add(_view);
            else { _scroll.Content = _view; _viewHost.Children.Add(_scroll); }
            int i = Array.IndexOf(Zooms, z);
            if (!fromCombo && i >= 0 && _zoom.SelectedIndex != i) _zoom.SelectedIndex = i;
            if (_peer.S.ZoomPercent != z) { _peer.S.ZoomPercent = z; _peer.S.Save(); }
            _view.Focus();
        }

        private void StepZoom(int dir)
        {
            int cur = _view.Zoom;
            if (cur == 0)
            {
                // da «adatta» si parte dalla percentuale più vicina a quella mostrata
                var img = _view.ImageSize;
                double eff = img.Width > 0 ? Math.Min(_viewHost.Bounds.Width / img.Width, _viewHost.Bounds.Height / img.Height) * 100 : 100;
                cur = Zooms.Skip(1).OrderBy(z => Math.Abs(z - eff)).First();
                SetZoom(cur);
                return;
            }
            int i = Array.IndexOf(Zooms, cur);
            int next = Math.Clamp(i + dir, 1, Zooms.Length - 1);
            SetZoom(Zooms[next]);
        }

        private void ToggleFullScreen()
        {
            bool on = !Shell.Current.IsFullScreen(this);
            Shell.Current.SetFullScreen(this, on);
            _fullBtn.Content = on ? L.T("Finestra") : L.T("Schermo intero");
            if (on) { ShowToolbar(true); _hideToolbarAt = DateTime.UtcNow.AddSeconds(3); }
            else ShowToolbar(true);
            _view.Focus();
        }

        // ------------------------------------------------------------------ posizione della plancia

        private void OnDockChanged() => Dispatcher.UIThread.Post(ApplyDock);

        /// <summary>Plancia sopra, a sinistra o a destra (sotto c'è la fascia arancione degli avvisi); sempre a scomparsa.</summary>
        private void ApplyDock()
        {
            _dock = Platform.IsMobile ? "sopra" : (_peer.S.ToolbarDock is "sinistra" or "destra" ? _peer.S.ToolbarDock : "sopra");
            bool side = _dock != "sopra";
            bool left = _dock == "sinistra";
            if (_bar != null && !Platform.IsMobile)
            {
                // di lato i comandi vanno in colonna, con lo scorrimento se la finestra è bassa
                if (side)
                {
                    var col = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
                    foreach (var c in _bar.Children.ToList()) { _bar.Children.Remove(c); c.HorizontalAlignment = HorizontalAlignment.Stretch; col.Children.Add(c); }
                    _toolbar.Child = new ScrollViewer { Content = col, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
                }
                else if (_toolbar.Child is ScrollViewer sv && sv.Content is StackPanel col)
                {
                    foreach (var c in col.Children.ToList()) { col.Children.Remove(c); c.HorizontalAlignment = HorizontalAlignment.Left; _bar.Children.Add(c); }
                    _toolbar.Child = _bar;
                }
            }
            if (_hideBtn != null) _hideBtn.Content = _dock == "sinistra" ? "◀" : _dock == "destra" ? "▶" : "▲";
            _toolbar.HorizontalAlignment = side ? (left ? HorizontalAlignment.Left : HorizontalAlignment.Right) : (Platform.IsMobile ? HorizontalAlignment.Stretch : HorizontalAlignment.Center);
            _toolbar.VerticalAlignment = side ? VerticalAlignment.Stretch : VerticalAlignment.Top;
            _toolbar.MaxWidth = side ? 260 : double.PositiveInfinity;
            _toolbar.BorderThickness = side ? (left ? new Thickness(0, 1, 1, 1) : new Thickness(1, 1, 0, 1)) : new Thickness(1, 0, 1, 1);
            _toolbar.CornerRadius = side ? (left ? new CornerRadius(0, 12, 12, 0) : new CornerRadius(12, 0, 0, 12)) : new CornerRadius(0, 0, 12, 12);

            // linguetta: in alto al centro, o lungo il bordo scelto con la scritta in verticale
            string label = Identity.Format(_number);
            var text = new TextBlock { Text = (_dock == "sinistra" ? "▶  " : _dock == "destra" ? "◀  " : "▼  ") + label, Foreground = Brushes.White, FontSize = 12 };
            _tab.Child = side
                ? new LayoutTransformControl { LayoutTransform = new RotateTransform(left ? 90 : -90), Child = text }
                : text;
            _tab.HorizontalAlignment = side ? (left ? HorizontalAlignment.Left : HorizontalAlignment.Right) : HorizontalAlignment.Center;
            _tab.VerticalAlignment = side ? VerticalAlignment.Center : VerticalAlignment.Top;
            _tab.CornerRadius = side ? (left ? new CornerRadius(0, 8, 8, 0) : new CornerRadius(8, 0, 0, 8)) : new CornerRadius(0, 0, 8, 8);
            _tab.Padding = side ? new Thickness(2, 14, 4, 14) : new Thickness(14, Platform.IsMobile ? 8 : 2, 14, Platform.IsMobile ? 8 : 4);
        }

        /// <summary>Puntatore sul bordo dove sta la plancia (per farla comparire anche senza la linguetta).</summary>
        private bool AtDockEdge(Point p) => _dock switch
        {
            "sinistra" => p.X < 6,
            "destra" => p.X > Bounds.Width - 6,
            _ => p.Y < 6,
        };

        /// <summary>Un menu o un elenco della plancia è aperto: la plancia non si nasconde sotto il menu.</summary>
        private bool MenuOpen()
        {
            foreach (var c in _toolbar.GetVisualDescendants())
            {
                if (c is Button b && b.Flyout is Avalonia.Controls.Primitives.FlyoutBase f && f.IsOpen) return true;
                if (c is ComboBox cb && cb.IsDropDownOpen) return true;
            }
            return false;
        }

        private void ShowToolbar(bool show)
        {
            _toolbar.IsVisible = show;
            _tab.IsVisible = !show;
            if (show && (!_toolbarPinned || Shell.Current.IsFullScreen(this))) _hideToolbarAt = DateTime.UtcNow.AddSeconds(Platform.IsMobile ? 5 : 3);
            else if (show) _hideToolbarAt = DateTime.MaxValue;
        }

        // (miglioria di Claude) altri collegati allo stesso PC remoto: si avvisa chi entra e chi esce
        private List<string> _others = new();

        private void OnOthers(ViewerSession s, List<(string number, string name)> list)
        {
            if (s != _session || IsExtraWindow) return;
            string Who((string number, string name) o)
            {
                string a = _peer.S.Find(o.number)?.Alias ?? "";
                return a.Length > 0 ? a : Identity.Format(o.number) + (o.name.Length > 0 ? " (" + o.name + ")" : "");
            }
            var now = list.Select(o => o.number).ToList();
            var come = list.Where(o => !_others.Contains(o.number)).Select(Who).ToList();
            int gone = _others.Count(n => !now.Contains(n));
            _others = now;
            SessionLog.Write($"SESSIONE collegati insieme al PC remoto: {(list.Count == 0 ? "nessun altro" : string.Join(", ", list.Select(o => Identity.Format(o.number))))}");
            if (come.Count > 0)
                ShowNote(L.F("Al PC remoto è collegato anche {0}: comandate insieme.", string.Join(", ", come)));
            else if (gone > 0)
                ShowNote(list.Count == 0 ? L.T("Gli altri si sono scollegati: ora al PC remoto ci sei solo tu.")
                    : L.F("Uno degli altri si è scollegato; restano collegati: {0}.", string.Join(", ", list.Select(Who))));
        }

        // (miglioria di Claude) collegamento senza mouse né tastiera per il tempo scelto: un minuto di avviso, poi si chiude.
        // L'ultimo comando vale per tutte le finestre aperte (monitor in più).
        private static DateTime _lastLocalInput = DateTime.UtcNow;
        private DateTime? _idleCloseAt;

        private DateTime _visibleAt = DateTime.UtcNow;

        /// <summary>La finestra del visore non si vede: ridotta a icona, nascosta o (Windows) coperta del tutto da altre finestre.</summary>
        private bool WindowHidden()
        {
            if (Platform.IsMobile) return Platform.AppInBackground;
            if (TopLevel.GetTopLevel(this) is not Window w) return false;
            if (!w.IsVisible || w.WindowState == WindowState.Minimized) return true;
            if (!OperatingSystem.IsWindows()) return false;
            try
            {
                var h = w.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
                return h != IntPtr.Zero && WinCover.IsCovered(h);
            }
            catch { return false; }
        }

        private void OnLocalInput()
        {
            _lastLocalInput = DateTime.UtcNow;
            if (_idleCloseAt != null) { _idleCloseAt = null; ShowNote(""); }
        }

        internal static string IdleText(int min) => min >= 60 ? (min % 60 == 0 ? L.F("{0} h", min / 60) : L.F("{0} h {1} min", min / 60, min % 60)) : L.F("{0} min", min);

        private void IdleCheck()
        {
            var s = _session;
            var S = _peer.S;
            if (s == null || s.IsClosed || s.State != AcceptState.Accepted || S.IdleNoLimit || S.IdleLimitMin <= 0) { _idleCloseAt = null; return; }
            // (miglioria di Claude) 0.7.4: il tempo conta solo mentre la finestra non si vede (ridotta a icona, nascosta o
            // coperta da altre finestre): chi guarda soltanto, per esempio per tenere d'occhio la stazione, non viene chiuso
            if (!WindowHidden()) { _visibleAt = DateTime.UtcNow; if (_idleCloseAt != null) { _idleCloseAt = null; ShowNote(""); } return; }
            if (_idleCloseAt == null)
            {
                var since = _lastLocalInput > _visibleAt ? _lastLocalInput : _visibleAt;
                if (DateTime.UtcNow - since < TimeSpan.FromMinutes(S.IdleLimitMin)) return;
                _idleCloseAt = DateTime.UtcNow.AddSeconds(60);
                SessionLog.Write($"SESSIONE finestra nascosta e nessun comando da {S.IdleLimitMin} min verso {Identity.Format(_number)}: chiudo tra 60 s se nessuno la riapre o tocca mouse e tastiera");
            }
            int left = (int)Math.Ceiling((_idleCloseAt.Value - DateTime.UtcNow).TotalSeconds);
            if (left <= 0)
            {
                _idleCloseAt = null;
                SessionLog.Write($"SESSIONE chiusa per inattività ({S.IdleLimitMin} min con la finestra nascosta e senza comandi)");
                Disconnect();
                return;
            }
            ShowNote(L.F("Nessun comando da {0}: il collegamento si chiude tra {1} s.", IdleText(S.IdleLimitMin), left));
            SetNoteAction(L.T("Resta collegato"), OnLocalInput);
        }

        private void Tick()
        {
            if (_toolbar.IsVisible && DateTime.UtcNow > _hideToolbarAt && !_toolbar.IsPointerOver && !MenuOpen())
            {
                _hideToolbarAt = DateTime.MaxValue;
                ShowToolbar(false);
            }
            var s = _session;
            if (s != null && s.State == AcceptState.Accepted && !s.IsClosed)
            {
                string rtt = double.IsNaN(s.RttMs) ? "—" : L.F("{0:F0} ms", s.RttMs);
                var img = _view.ImageSize;
                _stats.Text = L.F("{0:F0} fps · {1:F1} Mbit/s · {2} · {3}\n{4}×{5} · {6}", s.Fps, s.KbitPerSecond / 1000, rtt, s.Route, img.Width, img.Height, (s.VideoInfo.Length > 0 ? s.VideoInfo : "riquadri")) + (s.InputAllowed ? "" : L.T(" · solo visione"));
                int tc = s.ActiveTunnels.Count;
                _tunnelBtn.Content = tc > 0 ? L.F("Tunnel ▾ ({0})", tc) : L.T("Tunnel ▾");
                var rf = s.RemoteFiles;
                _files.Content = rf.count > 0 ? L.F("File ▾ ({0})", rf.count) : L.T("File ▾");
            }
        }

        // =================================================================== file

        private void SetDrawMode(bool on)
        {
            var s = _session;
            if (on && s?.PeerHas("draw") == false)
            {
                ShowNote(L.T("La lavagna richiede IP-DESK-CTRL 0.5.22 o successivo sul PC remoto."));
                _drawBtn.IsChecked = false;
                return;
            }
            if (_view.DrawMode == on) return;
            _view.DrawMode = on;
            if (!on) s?.SendDraw(DrawEvent.Clear, Array.Empty<float>());
            else ShowNote(L.T("Lavagna attiva: disegna col tasto sinistro, clic destro cancella. Il mouse non arriva al PC remoto finché non la chiudi."));
        }

        // =================================================================== accesso completo (servizio, UAC)

        private void SetNoteAction(string label, Action act)
        {
            _noteAction.Content = label;
            _noteActionFn = act;
            _noteAction.IsVisible = true;
            _note.IsVisible = true;
        }

        private void OnAccessChanged(ViewerSession s)
        {
            if (s != _session) return;
            _installSvcItem.IsVisible = s.RemoteService is 2 or 3;
            _installSvcItem.IsEnabled = s.RemoteService == 2;
            _installSvcItem.Header = s.RemoteService == 2
                ? L.T("Installa il servizio sul PC remoto (accesso completo)…")
                : L.T("Servizio non installabile da qui: sul PC remoto serve IP-DESK-CTRL installato con l'installatore");
            _adminMenu.IsVisible = s.RemoteService == 1;
            _adminMenu.IsEnabled = s.RemoteAdminRun;
            if (s.RemoteUac)
            {
                ShowNote(s.RemoteService == 1
                    ? "⚠ " + L.T("Richiesta UAC sul PC remoto: la vedi sullo schermo, rispondi Sì o No.")
                    : "⚠ " + L.T("Richiesta UAC sul PC remoto: senza il servizio di Windows non si vede da qui, deve rispondere chi è al PC."));
                _uacNoteShown = true;
                if (s.RemoteService == 2) SetNoteAction(L.T("Installa il servizio sul PC remoto…"), AskInstallService);
            }
            else if (_uacNoteShown) ShowNote(s.Note);
        }

        private void AskInstallService()
        {
            var s = _session;
            if (s == null) return;
            var ok = Ui.Btn(L.T("Installa"), true);
            var cancel = Ui.Btn(L.T("Annulla"));
            var content = Ui.Col(10,
                Ui.H1(L.T("Accesso completo sul PC remoto")),
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Il servizio di Windows di IP-DESK-CTRL fa vedere e comandare le richieste UAC, la schermata di blocco, Ctrl+Alt+Canc e i programmi da amministratore.") },
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Sul PC remoto Windows chiederà il permesso (UAC): chi è davanti deve rispondere Sì, una volta sola. Poi IP-DESK-CTRL si riavvia lì e il collegamento riprende da solo.") },
                Ui.Row(8, cancel, ok));
            var dlg = Shell.Current.ShowDialog(L.T("IP-DESK-CTRL · Accesso completo"), content, 480, false);
            cancel.Click += (_, _) => dlg.Close();
            ok.Click += (_, _) =>
            {
                dlg.Close();
                if (s != _session) return;
                s.InstallService();
                ShowNote(L.T("Richiesta mandata: chi è al PC remoto deve rispondere Sì alla finestra di Windows."));
            };
        }

        private void ToggleRecording()
        {
            if (_rec != null) { StopRecording(); return; }
            var s = _session;
            if (s == null) return;
            AskRecordingConsent(s, () => StartRecording(s));
        }

        /// <summary>Avviso di privacy prima di registrare: si parte solo spuntando il consenso.</summary>
        private void AskRecordingConsent(ViewerSession s, Action go)
        {
            var consent = new CheckBox { Content = new TextBlock { Text = L.T("Chi usa il PC remoto è d'accordo che la sessione venga registrata."), TextWrapping = TextWrapping.Wrap } };
            var ok = Ui.Btn(L.T("Registra"), true);
            ok.IsEnabled = false;
            consent.IsCheckedChanged += (_, _) => ok.IsEnabled = consent.IsChecked == true;
            var cancel = Ui.Btn(L.T("Annulla"));
            var lines = Ui.Col(10,
                Ui.H1("⏺ " + L.T("Registrazione e privacy")),
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Il video riprende tutto quello che compare sullo schermo del PC remoto: documenti, messaggi, posta, dati personali e anche password se vengono mostrate.") },
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Registra solo con il consenso di chi usa quel PC e rispettando le leggi sulla privacy (in Europa il GDPR). La responsabilità dell'uso del video è tua.") },
                new TextBlock { TextWrapping = TextWrapping.Wrap, Text = s.PeerHas("rec")
                    ? L.T("Chi è davanti al PC remoto vedrà un avviso che la sessione viene registrata. Il video resta solo su questo PC, nella cartella Video\\IP-DESK-CTRL, e non viene mandato da nessuna parte.")
                    : L.T("Attenzione: il PC remoto ha una versione che non mostra l'avviso di registrazione. Avvisa tu chi lo usa. Il video resta solo su questo PC, nella cartella Video\\IP-DESK-CTRL.") },
                consent,
                Ui.Row(8, cancel, ok));
            var dlg = Shell.Current.ShowDialog(L.T("IP-DESK-CTRL · Registrazione"), lines, 480, false);
            cancel.Click += (_, _) => dlg.Close();
            ok.Click += (_, _) => { dlg.Close(); if (s == _session && _rec == null) go(); };
        }

        private void StartRecording(ViewerSession s)
        {
            var r = IpDeskCtrl.Screen.SessionRecorder.Start(s.Decoder, Identity.Format(_number), out string err);
            if (r == null) { ShowNote(L.T("Registrazione non avviata: ") + err + "."); return; }
            _rec = r;
            s.SendRecording(true);
            SessionLog.Write($"REGISTRAZIONE: consenso di chi usa {Identity.Format(_number)} confermato da chi registra");
            _recBtn.Content = "⏹ REC";
            _recBtn.Foreground = Brushes.Red;
            ShowNote(L.F("Registrazione in corso in {0}", IpDeskCtrl.Screen.SessionRecorder.Folder));
        }

        private void StopRecording()
        {
            var r = _rec;
            if (r == null) return;
            _rec = null;
            r.Dispose();
            _session?.SendRecording(false);
            _recBtn.Content = "⏺";
            _recBtn.ClearValue(Button.ForegroundProperty);
            ShowNote(L.T("Registrazione salvata: ") + r.File, true, IpDeskCtrl.Screen.SessionRecorder.Folder);
        }

        private void ToggleChat(bool show)
        {
            if (_chat == null) return;
            if (show && _session?.PeerHas("chat") == false)
            {
                ShowNote(L.T("La chat richiede IP-DESK-CTRL 0.5.22 o successivo sul PC remoto."));
                return;
            }
            _chat.IsVisible = show;
            if (show) { _chatUnread = 0; _chatBtn.Content = L.T("Chat"); _chat.FocusInput(); }
        }

        private void ShowFilesMenu()
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted) return;
            var menu = new MenuFlyout();
            void Add(string text, bool enabled, Action a)
            {
                var mi = new MenuItem { Header = text, IsEnabled = enabled };
                mi.Click += (_, _) => a();
                menu.Items.Add(mi);
            }
            var rf = s.RemoteFiles;
            Add(rf.count > 0
                    ? L.F("Prendi qui i file copiati sul PC remoto ({0}{1}, {2})", rf.count, (rf.count == 1 ? ": " + rf.first : ""), Size(rf.bytes))
                    : L.T("Prendi qui i file copiati sul PC remoto (copiali prima con Ctrl+C)"),
                rf.count > 0 && s.InputAllowed, () => s.FetchRemoteFiles());
            if (!Platform.IsMobile)
                Add(L.T("Manda i file copiati su questo PC (incollali di là con Ctrl+V)"), s.InputAllowed, () => _ = SendLocalClipboardAsync());
            Add(L.T("Scegli file da mandare…"), s.InputAllowed, () => _ = PickAndSendAsync());
            if (!Platform.IsMobile) Add(L.T("Apri la cartella dei file ricevuti"), true, () => MainView.OpenPath(Platform.Received));
            // (miglioria di Claude) stampa remota nei due versi
            if (s.PeerHas("print"))
            {
                menu.Items.Add(new Separator());
                Add(L.T("Stampa un documento sul PC remoto…"), s.InputAllowed, () => _ = PickAndSendAsync(TransferPurpose.Print));
                if (s.PeerHas("printer"))
                    Add(s.PrintHereOn ? L.T("✓ Le stampe del PC remoto arrivano qui (stampante «IP-DESK-CTRL»)") : L.T("Fai arrivare qui le stampe del PC remoto (stampante «IP-DESK-CTRL»)"),
                        s.InputAllowed, () => s.SetPrintHere(!s.PrintHereOn));
            }
            if (s.PeerHas("drive"))
            {
                menu.Items.Add(new Separator());
                if (s.SharedFolder.Length > 0)
                    Add(L.F("Togli la cartella condivisa ({0}{1})", System.IO.Path.GetFileName(s.SharedFolder.TrimEnd('/', '\\')), (s.DriveMounted.Length > 0 ? " → " + s.DriveMounted : "")), true, () => s.StopSharing());
                else
                {
                    Add(L.T("Condividi una cartella come disco del PC remoto…"), s.InputAllowed, () => _ = ShareFolderAsync(false));
                    Add(L.T("Condividi una cartella in sola lettura…"), s.InputAllowed, () => _ = ShareFolderAsync(true));
                }
            }
            if (!Platform.IsMobile)
            {
                menu.Items.Add(new Separator());
                var fs = s.Files;
                Add(fs != null ? L.T("Gestione file a due pannelli…") : L.T("Gestione file a due pannelli (il PC remoto va aggiornato)"),
                    fs != null && s.InputAllowed,
                    () => FileManager.Open(TopLevel.GetTopLevel(this) as Window, fs!, Identity.Format(_number)));
            }
            if (!s.InputAllowed) Add(L.T("(solo visione: i file non sono permessi)"), false, () => { });
            menu.ShowAt(_files);
        }

        private static string Size(long b) => b >= 1 << 30 ? $"{b / (double)(1 << 30):F1} GB" : b >= 1 << 20 ? $"{b / (double)(1 << 20):F1} MB" : L.F("{0} kB", Math.Max(1, b / 1024));

        private async Task SendLocalClipboardAsync()
        {
            var s = _session;
            var clip = Platform.Clipboard;
            if (s == null || clip == null) return;
            var files = await clip.GetFilesAsync();
            if (files.Count == 0) { ShowNote(L.T("Negli appunti di questo PC non ci sono file: copiali prima (Ctrl+C in Esplora file o nel Finder).")); return; }
            await Task.Run(() => s.SendFilesAsync(SessionBase.FromPaths(files), TransferPurpose.Paste));
        }

        /// <summary>File copiati sul PC remoto: arrivano da soli negli appunti di qua (fino a 2 GB).</summary>
        // (miglioria di Claude) schermo del PC remoto molto più grande della finestra (per esempio 4K): una volta per
        // sessione si dice la risoluzione e si propone come vederlo
        private bool _resNoticeShown;

        private void CheckResolution(ViewerSession s)
        {
            if (_resNoticeShown || IsExtraWindow || s.State != AcceptState.Accepted || s.Monitors.Count == 0) return;
            int iw = _view.ImageWidth;
            if (iw <= 0) return;
            int mi = Math.Clamp(s.SelectedMonitor, 0, s.Monitors.Count - 1);
            var m = s.Monitors[mi];
            _resNoticeShown = true;
            // (miglioria di Claude) collegati solo tramite il relè sui server MQTT (ultima strada): funziona ma è lento,
            // si spiega come avere un collegamento più veloce
            if (s.Link.IsRelay)
            {
                SessionLog.Write("SESSIONE passa dal relè MQTT: immagine lenta, consigliati UPnP sul router o la rete Wi-Fi");
                ShowNote(L.T("Collegato passando dai server MQTT (ultima strada): l'immagine arriva lenta. Per un collegamento veloce attiva UPnP sul router di almeno uno dei due PC, oppure collega il telefono al Wi-Fi."));
                return;
            }
            if (m.W < 2560 || iw >= m.W * 0.7) return;
            SessionLog.Write($"SCHERMO il PC remoto è {m.W}×{m.H}: qui arriva rimpicciolito a {iw} punti di larghezza, propongo come vederlo");
            ShowNote(L.F("Il PC remoto ha uno schermo {0}×{1}: qui lo vedi rimpicciolito alla finestra e i testi piccoli si leggono male.", m.W, m.H), true);
            SetNoteAction(L.T("Come vederlo…"), () =>
            {
                var fl = new MenuFlyout();
                var full = new MenuItem { Header = L.T("Più nitido: a grandezza naturale (100 %), scorrendo l'immagine") };
                full.Click += (_, _) => { int i = Array.IndexOf(Zooms, 100); if (i >= 0) _zoom.SelectedIndex = i; };
                fl.Items.Add(full);
                if (_fitRes.IsVisible)
                {
                    var res = new MenuItem { Header = L.T("Testi più grandi: il PC remoto passa a una risoluzione adatta a questa finestra (a fine collegamento torna com'era)") };
                    res.Click += (_, _) => _fitRes.IsChecked = true;
                    fl.Items.Add(res);
                }
                var keep = new MenuItem { Header = L.T("Va bene così: adattato alla finestra") };
                keep.Click += (_, _) => { int i = Array.IndexOf(Zooms, 0); if (i >= 0) _zoom.SelectedIndex = i; };
                fl.Items.Add(keep);
                fl.ShowAt(_noteAction);
            });
        }

        private static string DesktopFolder()
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) d = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return d;
        }

        private void AutoFetch(ViewerSession s, int count, long bytes, string first)
        {
            // (miglioria di Claude) «già copiati prima del collegamento» solo se l'annuncio arriva nei primi secondi
            bool firstSeen = !_remoteFilesSeen && DateTime.UtcNow - _sessionStartedAt < TimeSpan.FromSeconds(8);
            _remoteFilesSeen = true;
            if (count <= 0) return;
            string head = $"APPUNTI il PC remoto annuncia {count} file/cartelle copiati ({first}, {Size(bytes)}): ";
            if (!s.ClipShare) { SessionLog.Write(head + "non li prendo (appunti non condivisi)"); return; }   // (miglioria di Claude)
            if (Platform.IsMobile || !s.InputAllowed || s.State != AcceptState.Accepted)
            {
                SessionLog.Write(head + "non li prendo " + (Platform.IsMobile ? "(telefono: usa File › Prendi)" : !s.InputAllowed ? "(hai solo la visione)" : "(sessione non accettata)"));
                return;
            }
            if (firstSeen)
            {
                SessionLog.Write(head + "erano già negli appunti prima del collegamento: non li prendo da solo, propongo il pulsante");
                ShowNote(L.F("Sul PC remoto ci sono file copiati: {0} ({1}).", first, Size(bytes)));
                SetNoteAction(L.T("Prendili qui"), () => { s.FetchRemoteFiles(); ShowNote(L.T("Prendo i file copiati sul PC remoto…")); });
                ShowNote(L.F("Sul PC remoto erano già copiati {0} elementi: se ti servono, File › «Prendi qui i file copiati sul PC remoto».", count));
                return;
            }
            if (bytes > AutoFetchMax)
            {
                SessionLog.Write(head + "oltre 2 GB, non li prendo da solo");
                ShowNote(L.F("Sul PC remoto hai copiato {0} elementi ({1}): troppi per portarli qui da soli, usa File › «Prendi qui i file copiati sul PC remoto».", count, Size(bytes)), true);
                return;
            }
            SessionLog.Write($"FILE copiati sul PC remoto ({count}, {Size(bytes)}): li porto negli appunti di qua");
            s.FetchRemoteFiles();
        }

        /// <summary>Ogni 1,5 s legge quali file ci sono negli appunti di questo PC (serve a Ctrl+V nella finestra).</summary>
        private void PollLocalClipFiles()
        {
            if (Platform.IsMobile || _clipPolling || DateTime.UtcNow < _nextClipPoll) return;
            var s = _session;
            var clip = Platform.Clipboard;
            if (s == null || clip == null || s.State != AcceptState.Accepted || !s.InputAllowed) return;
            _nextClipPoll = DateTime.UtcNow.AddSeconds(1.5);
            _clipPolling = true;
            _ = Task.Run(async () =>
            {
                try { var f = await clip.GetFilesAsync(); Dispatcher.UIThread.Post(() => _localClipFiles = f); }
                catch (Exception ex)
                {
                    if (!_clipErrLogged) { _clipErrLogged = true; SessionLog.Write("APPUNTI di questo PC non leggibili (file): " + ex.Message); }
                }
                finally { _clipPolling = false; }
            });
        }

        /// <summary>
        /// Ctrl+V nella finestra: se negli appunti di qua ci sono file nuovi (copiati in Esplora file, nel Finder…)
        /// li manda e di là si incollano appena arrivano; altrimenti il Ctrl+V passa normalmente.
        /// </summary>
        private bool PasteLocalFiles()
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted || !s.InputAllowed || Platform.IsMobile) return false;
            if (!s.ClipShare) return false;                     // (miglioria di Claude) appunti non condivisi: Ctrl+V passa e basta
            var files = _localClipFiles;
            if (files.Count == 0 || HostSession.SamePaths(files, _exchangedFiles))
            {
                SessionLog.Write("APPUNTI Ctrl+V nella finestra del visore: " + (files.Count == 0 ? "negli appunti di questo PC non ci sono file" : "i file negli appunti sono già stati scambiati") + ", il tasto passa al PC remoto");
                return false;
            }
            _exchangedFiles = new List<string>(files);
            SessionLog.Write($"FILE Ctrl+V nella finestra: mando {files.Count} elementi copiati qui");
            ShowNote(files.Count == 1 ? L.T("Mando il file copiato qui: di là si incolla appena arriva.") : L.F("Mando i {0} elementi copiati qui: di là si incollano appena arrivano.", files.Count));
            _ = Task.Run(() => s.SendFilesAsync(SessionBase.FromPaths(files), TransferPurpose.PasteKeys));
            return true;
        }

        private async Task PickAndSendAsync(TransferPurpose purpose = TransferPurpose.Paste)
        {
            var s = _session;
            var top = TopLevel.GetTopLevel(this);
            if (s == null || top == null) return;
            var picked = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true,
                Title = purpose == TransferPurpose.Print ? L.T("Documenti da stampare sul PC remoto") : L.T("File da mandare al PC remoto") });
            if (picked.Count == 0) return;
            var items = new List<TransferItem>();
            foreach (var f in picked)
            {
                long size = 0;
                try { size = (long)((await f.GetBasicPropertiesAsync()).Size ?? 0); } catch { }
                var file = f;
                items.Add(new TransferItem(f.Name, size, async () => await file.OpenReadAsync()));
            }
            await Task.Run(() => s.SendFilesAsync(items, purpose));
        }

        private void OnDrop(DragEventArgs e)
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted || !s.InputAllowed)
            {
                SessionLog.Write("FILE trascinati sul visore ma non inviati: " + (s == null ? "nessuna sessione" : s.State != AcceptState.Accepted ? "sessione non ancora accettata" : "mouse e tastiera non consentiti dal PC remoto"));
                return;
            }
            var paths = (e.Data.GetFiles() ?? Enumerable.Empty<IStorageItem>()).Select(i => i.TryGetLocalPath()).Where(p => p != null).Cast<string>().ToList();
            SendDropped(s, paths, e.GetPosition(_view));
        }

        /// <summary>File rilasciati sulla finestra (trascinamento OLE di Avalonia o riserva WM_DROPFILES di Windows).</summary>
        private void OnNativeDrop(List<string> paths, Point inWindow)
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted || !s.InputAllowed)
            {
                SessionLog.Write("FILE trascinati sul visore ma non inviati: " + (s == null ? "nessuna sessione" : s.State != AcceptState.Accepted ? "sessione non ancora accettata" : "mouse e tastiera non consentiti dal PC remoto"));
                return;
            }
            var top = TopLevel.GetTopLevel(this);
            var p = top != null ? top.TranslatePoint(inWindow, _view) ?? new Point(-1, -1) : new Point(-1, -1);
            SendDropped(s, paths, p);
        }

        private void SendDropped(ViewerSession s, List<string> paths, Point p)
        {
            SessionLog.Write($"FILE trascinati sul visore: {paths.Count} da inviare");
            if (paths.Count == 0) return;
            // il puntatore del PC remoto va dove sono stati lasciati i file: lì verranno incollati
            var img = _view.ImagePoint(p);
            if (img != null) s.MouseMove(img.Value.x, img.Value.y);
            else SessionLog.Write("FILE rilasciati fuori dall'immagine del PC remoto: si incollano dove si trova ora il suo puntatore");
            _ = Task.Run(() => s.SendFilesAsync(SessionBase.FromPaths(paths), TransferPurpose.Drop));
        }

        private void OnTransfer(TransferProgress t)
        {
            _transfer.IsVisible = true;
            _transferText.Text = t.Message;
            _transferBar.Value = t.Total > 0 ? t.Done * 100.0 / t.Total : (t.Finished ? 100 : 0);
            if (t.Finished)
            {
                var stop = DateTime.UtcNow.AddSeconds(6);
                DispatcherTimer.RunOnce(() => { if (DateTime.UtcNow >= stop.AddSeconds(-0.5)) _transfer.IsVisible = false; }, TimeSpan.FromSeconds(6));
            }
        }

        // =================================================================== tastiera del telefono

        private void BuildKeysBar()
        {
            RebuildKeysBar();
            _keysBar.Background = new SolidColorBrush(Color.FromArgb(235, 24, 28, 36));
            _keysBar.VerticalAlignment = VerticalAlignment.Bottom;
            _keysBar.Padding = new Thickness(4);

            _kbd.TextChanged += (_, _) => OnKbdText();
            _kbd.KeyDown += (_, e) =>
            {
                var s = _session;
                if (s == null) return;
                if (e.Key == Key.Enter) { WithMods(() => s.Combo(28)); e.Handled = true; }
                else if (e.Key == Key.Back && (_kbd.Text ?? "").Length <= Sentinel.Length) { WithMods(() => s.Combo(14)); e.Handled = true; }
            };
        }

        /// <summary>Barra dei tasti sopra la tastiera del telefono, con i tasti scelti in «Tocco e gesti».</summary>
        private void RebuildKeysBar()
        {
            var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            _bar = bar;
            foreach (string id in _peer.S.TouchInput.Keys)
            {
                if (!SpecialKeys.ById.TryGetValue(id, out var k)) continue;
                if (k.Kind == "mod")
                {
                    var t = id switch { "ctrl" => _ctrl, "alt" => _alt, "win" => _win, _ => _shift };
                    t.Margin = new Thickness(2);
                    if (t.Parent is Panel old) old.Children.Remove(t);
                    bar.Children.Add(t);
                    continue;
                }
                if (k.Kind == "dict" && Platform.Dictate == null) continue;
                Button b = k.Repeat ? new RepeatButton { Delay = 400, Interval = 70 } : new Button();
                b.Content = k.Label;
                b.MinWidth = 44;
                b.Margin = new Thickness(2);
                var key = k;
                b.Click += (_, _) => { SendSpecial(key); _kbd.Focus(); };
                bar.Children.Add(b);
            }
            var done = new Button { Content = L.T("Chiudi tastiera"), Margin = new Thickness(2) };
            done.Click += (_, _) => ToggleKeyboard();
            bar.Children.Add(done);
            _keysBar.Child = bar;
        }

        /// <summary>Un tasto speciale (barra o pannello scorciatoie), con i modificatori attivi.</summary>
        private void SendSpecial(SpecialKey k)
        {
            var s = _session;
            if (s == null) return;
            switch (k.Kind)
            {
                case "vol+": s.Volume(VolumeControl.Up); return;
                case "vol-": s.Volume(VolumeControl.Down); return;
                case "mute": s.Volume(VolumeControl.Mute); return;
                case "dict": _ = DictateAsync(); return;
                case "combo": s.Combo(k.Keys); return;
                case "mod": return;
            }
            WithMods(() => s.Combo(k.Keys));
        }

        // =================================================================== gesti, pannello scorciatoie, dettatura

        private void OnTouchAction(string action)
        {
            switch (action)
            {
                case TouchActions.Keyboard: ToggleKeyboard(); break;
                case TouchActions.Dictation: _ = DictateAsync(); break;
                case TouchActions.Shortcuts: OpenPanel(false); break;
            }
        }

        private async Task DictateAsync()
        {
            var s = _session;
            if (s == null) return;
            if (Platform.Dictate == null) { ShowNote(L.T("La dettatura c'è solo sul telefono: qui usa la tastiera.")); return; }
            string? text = await Platform.Dictate();
            if (string.IsNullOrWhiteSpace(text)) { ShowNote(L.T("Dettatura annullata o nessun servizio di riconoscimento vocale sul telefono.")); return; }
            s.Text(text);
            _view.Focus();
        }

        private void BuildPanel()
        {
            foreach (string id in SpecialKeys.Panel)
            {
                var k = SpecialKeys.ById[id];
                var b = new Button { Content = k.Label, MinWidth = 64, MinHeight = 48 };
                b.Click += (_, _) => { _panelLast = _panelKeys.Children.IndexOf(b); SendSpecial(k); ClosePanel(); };
                _panelKeys.Children.Add(b);
            }
            var close = new Button { Content = "✕", MinWidth = 48, MinHeight = 48 };
            close.Click += (_, _) => ClosePanel();
            _panelScroll.Content = _panelKeys;
            _panel.Child = new DockPanel { Children = { close, _panelScroll } };
            DockPanel.SetDock(close, Dock.Right);
            _panel.Background = new SolidColorBrush(Color.FromArgb(235, 24, 28, 36));
            _panel.CornerRadius = new CornerRadius(12);
            _panel.Padding = new Thickness(6);
            _panel.Margin = new Thickness(12, 0, 12, 24);
            _panel.HorizontalAlignment = HorizontalAlignment.Center;
            _panel.VerticalAlignment = VerticalAlignment.Bottom;
        }

        private void OpenPanel(bool hold)
        {
            _panelHold = hold;
            _panelCancel = false;
            _panelStart = _panelIndex = Math.Clamp(_panelLast, 0, SpecialKeys.Panel.Length - 1);
            _panel.IsVisible = true;
            Highlight();
        }

        private void PanelMove(double dx, double dy)
        {
            if (!_panelHold) return;
            _panelCancel = Math.Abs(dy) > 96;
            _panelIndex = Math.Clamp(_panelStart + (int)Math.Round(dx / 48), 0, SpecialKeys.Panel.Length - 1);
            Highlight();
        }

        private void PanelRelease()
        {
            if (!_panelHold) return;
            _panelHold = false;
            if (_panelCancel) { ClosePanel(); return; }
            if (_panelIndex == _panelStart) { Highlight(); return; }      // sollevato senza scorrere: resta aperto per i tocchi
            _panelLast = _panelIndex;
            SendSpecial(SpecialKeys.ById[SpecialKeys.Panel[_panelIndex]]);
            ClosePanel();
        }

        private void Highlight()
        {
            for (int i = 0; i < _panelKeys.Children.Count; i++)
            {
                var c = _panelKeys.Children[i];
                bool on = i == _panelIndex && (_panelHold || i == _panelLast);
                if (on && !c.Classes.Contains("accent")) c.Classes.Add("accent");
                if (!on) c.Classes.Remove("accent");
                if (on) c.BringIntoView();
            }
            _panel.Opacity = _panelCancel ? 0.5 : 1;
        }

        private void ClosePanel()
        {
            _panel.IsVisible = false;
            _panelHold = false;
            _view.Focus();
        }

        // =================================================================== microfono, risoluzione, cartella condivisa

        private void ToggleMic()
        {
            var s = _session;
            if (s == null) return;
            bool on = _mic.IsChecked == true;
            if (on == s.MicOn) return;
            string err = s.SetMic(on);
            if (err.Length > 0) { ShowNote(err); _mic.IsChecked = false; return; }
            if (_peer.S.SendMic != on) { _peer.S.SendMic = on; _peer.S.Save(); }
        }

        private (int, int) _viewSent = (-1, -1), _viewPending = (-1, -1);
        private ViewerSession? _viewSession;

        /// <summary>
        /// Spazio per l'immagine in pixel veri → al PC remoto, che non manda più pixel di quelli che si vedono
        /// (finestra piccola = meno banda). Con lo zoom si chiede l'immagine intera. Si manda quando la misura
        /// resta uguale per due controlli di fila (mezzo secondo l'uno), non a ogni pixel di ridimensionamento.
        /// </summary>
        private void UpdateViewSize()
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted) return;
            if (!ReferenceEquals(s, _viewSession)) { _viewSession = s; _viewSent = (-1, -1); }
            double sc = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            var b = _viewHost.Bounds;
            (int, int) want = _view.Magnified || b.Width < 80 || b.Height < 60 ? (0, 0) : ((int)Math.Round(b.Width * sc), (int)Math.Round(b.Height * sc));
            if (want == _viewSent) { _viewPending = want; return; }
            if (want != _viewPending) { _viewPending = want; return; }
            _viewSent = want;
            s.SendViewSize(want.Item1, want.Item2);
        }

        /// <summary>Dimensione della vista in pixel veri → al PC remoto (dopo un attimo di pausa nel ridimensionare).</summary>
        private void SendResize()
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted || _fitRes.IsChecked != true) return;
            double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
            int w = (int)Math.Round(_viewHost.Bounds.Width * scale), h = (int)Math.Round(_viewHost.Bounds.Height * scale);
            if (w < 200 || h < 200 || (w, h) == _lastResize) return;
            _lastResize = (w, h);
            s.RequestResize(w, h);
        }

        // =================================================================== tunnel di porte

        private HistoryEntry? Entry => _peer.S.Find(_number);

        private List<TunnelSpec> SavedTunnels() =>
            (Entry?.Tunnels ?? new List<string>()).Select(TunnelSpec.Parse).Where(t => t != null).Cast<TunnelSpec>().ToList();

        private void SaveTunnels(List<TunnelSpec> list)
        {
            var e = Entry;
            if (e == null) return;
            e.Tunnels = list.Select(t => t.ToString()).ToList();
            _peer.S.Save();
        }

        private void StartSavedTunnels(ViewerSession s)
        {
            var e = Entry;
            if (e == null || !e.TunnelsAuto) return;
            var errors = new List<string>();
            foreach (var t in SavedTunnels())
            {
                string err = s.StartTunnel(t);
                if (err.Length > 0) errors.Add(err);
            }
            if (errors.Count > 0) ShowNote(string.Join("\n", errors));
        }

        private void ShowTunnels()
        {
            var s = _session;
            if (s == null) return;
            var list = new StackPanel { Spacing = 6 };
            void Refresh()
            {
                list.Children.Clear();
                var saved = SavedTunnels();
                var active = s.ActiveTunnels;
                if (saved.Count == 0) list.Children.Add(Ui.Sub(L.T("Nessun tunnel. Aggiungine uno qui sotto: un programma di qui che si collega a 127.0.0.1:porta locale raggiunge l'indirizzo indicato, visto dal PC remoto.")));
                foreach (var t in saved)
                {
                    bool on = active.Any(a => a.LocalPort == t.LocalPort);
                    var onOff = Ui.Btn(on ? L.T("Ferma") : L.T("Avvia"));
                    var spec = t;
                    onOff.Click += (_, _) =>
                    {
                        if (s.ActiveTunnels.Any(a => a.LocalPort == spec.LocalPort)) s.StopTunnel(spec.LocalPort);
                        else { string err = s.StartTunnel(spec); if (err.Length > 0) ShowNote(err); }
                        Refresh();
                    };
                    var del = Ui.Btn(L.T("Togli"));
                    del.Click += (_, _) =>
                    {
                        s.StopTunnel(spec.LocalPort);
                        SaveTunnels(SavedTunnels().Where(x => x.LocalPort != spec.LocalPort).ToList());
                        Refresh();
                    };
                    var btns = Ui.Row(6, onOff, del);
                    DockPanel.SetDock(btns, Dock.Right);
                    var label = new TextBlock
                    {
                        Text = (on ? "● " : "○ ") + $"127.0.0.1:{t.LocalPort} → {t.Host}:{t.Port}" + (t.Name.Length > 0 ? $"  ({t.Name})" : ""),
                        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0)
                    };
                    list.Children.Add(new DockPanel { Children = { btns, label } });
                }
            }
            Refresh();

            var preset = new ComboBox { ItemsSource = new[] { L.T("Scegli un modello…") }.Concat(TunnelSpec.Presets.Select(p => $"{p.Name}: {p.Host}:{p.Port}")).ToList(), SelectedIndex = 0, MinWidth = 260 };
            var local = new TextBox { Watermark = L.T("Porta di qui"), Width = 110 };
            var host = new TextBox { Watermark = L.T("Indirizzo dal PC remoto"), Text = "127.0.0.1", Width = 190 };
            var port = new TextBox { Watermark = L.T("Porta"), Width = 90 };
            var name = new TextBox { Watermark = L.T("Nome (facoltativo)"), Width = 190 };
            preset.SelectionChanged += (_, _) =>
            {
                if (preset.SelectedIndex <= 0) return;
                var p = TunnelSpec.Presets[preset.SelectedIndex - 1];
                local.Text = p.LocalPort.ToString(); host.Text = p.Host; port.Text = p.Port.ToString(); name.Text = p.Name;
                if (p.LocalPort != p.Port)
                    ShowNote($"{p.Name}: di qua la porta è {p.LocalPort} (la {p.Port} di solito è già occupata da un {p.Name.Split(' ')[0]} locale). " +
                             L.F("Nel programma di qua (WSJT-X, log…) imposta 127.0.0.1:{0}; arriva alla {1} del PC remoto.", p.LocalPort, p.Port), true);
            };
            var add = Ui.Btn(L.T("Aggiungi e avvia"), true);
            add.Click += (_, _) =>
            {
                if (!int.TryParse(local.Text, out int lp) || lp is <= 0 or > 65535 || !int.TryParse(port.Text, out int rp) || rp is <= 0 or > 65535 || string.IsNullOrWhiteSpace(host.Text))
                { ShowNote(L.T("Scrivi la porta di qui, l'indirizzo e la porta (1–65535).")); return; }
                var spec = new TunnelSpec(lp, host.Text!.Trim(), rp, (name.Text ?? "").Trim().Replace("|", " "));
                var saved = SavedTunnels().Where(x => x.LocalPort != lp).ToList();
                saved.Add(spec);
                SaveTunnels(saved);
                string err = s.StartTunnel(spec);
                if (err.Length > 0) ShowNote(err);
                Refresh();
            };
            var auto = new CheckBox { Content = L.T("Avvia questi tunnel da soli a ogni collegamento con questo PC"), IsChecked = Entry?.TunnelsAuto ?? true };
            auto.IsCheckedChanged += (_, _) => { var e = Entry; if (e != null) { e.TunnelsAuto = auto.IsChecked == true; _peer.S.Save(); } };
            var close = Ui.Btn(L.T("Chiudi"));
            var content = new ScrollViewer
            {
                MaxHeight = 620,
                Content = Ui.Col(10,
                    Ui.H1(L.T("Tunnel di porte")),
                    Ui.Sub(L.T("Per la radio: un programma di qui (WSJT-X, log, rotore…) si collega a 127.0.0.1:porta e arriva a rigctld, flrig o all'interfaccia web della radio del PC remoto. Tutto passa nel collegamento cifrato."), 12),
                    list,
                    Ui.Lbl(L.T("NUOVO TUNNEL")),
                    preset,
                    new WrapPanel { Children = { local, new TextBlock { Text = " → ", VerticalAlignment = VerticalAlignment.Center }, host, new TextBlock { Text = " : ", VerticalAlignment = VerticalAlignment.Center }, port } },
                    name,
                    auto,
                    Ui.Row(10, add, close))
            };
            var h = Shell.Current.ShowDialog(L.T("IP-DESK-CTRL · tunnel di porte"), content, 620, false);
            close.Click += (_, _) => h.Close();
        }

        private async Task ShareFolderAsync(bool readOnly)
        {
            var s = _session;
            var top = TopLevel.GetTopLevel(this);
            if (s == null || top == null) return;
            string? path = null;
            if (Platform.IsMobile) path = Platform.Received;       // su Android: la cartella dei file ricevuti
            else
            {
                var picked = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = L.T("Cartella da far vedere al PC remoto come disco"), AllowMultiple = false });
                path = picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
            }
            if (string.IsNullOrEmpty(path)) return;
            _peer.S.SharedFolder = path;
            _peer.S.SharedReadOnly = readOnly;
            _peer.S.Save();
            s.ShareFolder(path, readOnly);
            ShowNote(L.T("Monto la cartella sul PC remoto…"));
        }

        private void ToggleKeyboard()
        {
            bool show = !_keysBar.IsVisible;
            _keysBar.IsVisible = show;
            if (show) { _kbd.Text = Sentinel; _kbd.CaretIndex = Sentinel.Length; _kbd.Focus(); }
            else _view.Focus();
        }

        private bool AnyMod => _ctrl.IsChecked == true || _alt.IsChecked == true || _win.IsChecked == true;

        /// <summary>Preme i modificatori attivi intorno all'azione, poi li spegne (tasti «a una botta»).</summary>
        private void WithMods(Action a)
        {
            var s = _session;
            if (s == null) return;
            var mods = new List<int>();
            if (_ctrl.IsChecked == true) mods.Add(KeyMap.LeftCtrl);
            if (_alt.IsChecked == true) mods.Add(KeyMap.LeftAlt);
            if (_win.IsChecked == true) mods.Add(KeyMap.LeftMeta);
            if (_shift.IsChecked == true) mods.Add(KeyMap.LeftShift);
            foreach (int m in mods) s.Key(m, true);
            a();
            for (int i = mods.Count - 1; i >= 0; i--) s.Key(mods[i], false);
            _ctrl.IsChecked = _alt.IsChecked = _win.IsChecked = _shift.IsChecked = false;
        }

        /// <summary>
        /// La tastiera del telefono manda testo, non tasti: il campo nascosto parte con due spazi; quello che
        /// si aggiunge va all'altro PC come testo, quello che si cancella diventa Backspace.
        /// </summary>
        private void OnKbdText()
        {
            if (_kbdBusy) return;
            var s = _session;
            string t = _kbd.Text ?? "";
            string added = "";
            int deleted = 0;
            if (t.StartsWith(Sentinel)) added = t[Sentinel.Length..];
            else if (t.Length < Sentinel.Length) deleted = Sentinel.Length - t.Length;
            else added = t.TrimStart();
            if (s != null)
            {
                for (int i = 0; i < deleted; i++) { s.Key(14, true); s.Key(14, false); }
                if (added.Length > 0)
                {
                    if (AnyMod || _shift.IsChecked == true)
                    {
                        // con un modificatore si mandano tasti (Ctrl+C, Alt+F…), non testo
                        foreach (char ch in added)
                        {
                            var probe = new KeyProbe();
                            AsciiKeys.Type(probe, ch.ToString().ToLowerInvariant());
                            if (probe.Key > 0) WithMods(() => { s.Key(probe.Key, true); s.Key(probe.Key, false); });
                        }
                    }
                    else s.Text(added);
                }
            }
            _kbdBusy = true;
            _kbd.Text = Sentinel;
            _kbd.CaretIndex = Sentinel.Length;
            _kbdBusy = false;
        }

        /// <summary>Raccoglie il primo tasto che <see cref="AsciiKeys"/> premerebbe (per lettere e cifre con un modificatore).</summary>
        private sealed class KeyProbe : IInputSink
        {
            public int Key;
            public void MoveTo(int x, int y) { }
            public void Button(int button, bool down) { }
            public void Wheel(int dx, int dy) { }
            void IInputSink.Key(int evdev, bool down) { if (down && Key == 0 && evdev != KeyMap.LeftShift) Key = evdev; }
            public void Text(string text) { }
            public string Note => "";
            public void Dispose() { }
        }

        // =================================================================== registro in diretta del collegamento
        // Finestra scura come quella dell'abbinamento di IP-TRX-CTRL: ogni passo del collegamento con l'ora e un
        // segno (▶ inviato, ◀ ricevuto, ✓ riuscito, ✗ non riuscito). Le righe sono quelle del registro, in italiano.

        private readonly StackPanel _traceLines = new() { Spacing = 0 };
        private readonly ScrollViewer _traceScroll = new() { Height = 230, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly Border _trace = new() { IsVisible = false };
        private readonly System.Text.StringBuilder _traceText = new();
        private bool _tracing;
        private static readonly FontFamily Mono = new("Consolas, Menlo, DejaVu Sans Mono, monospace");
        private static readonly IBrush TBg = new SolidColorBrush(Color.Parse("#0E1116")), TText = new SolidColorBrush(Color.Parse("#C9D1D9")),
            TMuted = new SolidColorBrush(Color.Parse("#6E7681")), TSend = new SolidColorBrush(Color.Parse("#58A6FF")),
            TRecv = new SolidColorBrush(Color.Parse("#D2A8FF")), TOk = new SolidColorBrush(Color.Parse("#3FB950")), TErr = new SolidColorBrush(Color.Parse("#F85149"));

        private Control BuildTrace()
        {
            _traceScroll.Content = _traceLines;
            var legend = new TextBlock { Text = L.T("▶ inviato · ◀ ricevuto · ✓ riuscito · ✗ non riuscito"), FontSize = 11, Foreground = TMuted, VerticalAlignment = VerticalAlignment.Center };
            var copy = new Button { Content = L.T("Copia registro"), FontSize = 11, Padding = new Thickness(8, 2), HorizontalAlignment = HorizontalAlignment.Right };
            copy.Click += async (_, _) =>
            {
                string t; lock (_traceText) t = _traceText.ToString();
                try { var cb = TopLevel.GetTopLevel(this)?.Clipboard; if (cb != null) await cb.SetTextAsync(t); } catch { }
            };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 6) };
            head.Children.Add(legend);
            Grid.SetColumn(copy, 1);
            head.Children.Add(copy);
            _trace.Background = TBg;
            _trace.CornerRadius = new CornerRadius(8);
            _trace.Padding = new Thickness(10, 8);
            _trace.Child = new StackPanel { Children = { head, _traceScroll } };
            SessionLog.Written += OnTraceLine;
            DetachedFromVisualTree += (_, _) => SessionLog.Written -= OnTraceLine;
            return _trace;
        }

        private void StartTrace()
        {
            lock (_traceText) _traceText.Clear();
            _traceLines.Children.Clear();
            _trace.IsVisible = true;
            _tracing = true;
        }

        /// <summary>Righe del registro che riguardano il collegamento (porte, broker, UDP…), solo mentre ci si collega.</summary>
        private void OnTraceLine(string line)
        {
            if (!_tracing) return;
            string first = line.Split(' ', 2)[0];
            if (first is not ("PORTE" or "UDP" or "STUN" or "SESSIONE" or "VERSIONI" or "AGGIORNAMENTI" or "MQTT" or "ERRORE")) return;
            if (first == "MQTT" && (line.Contains("pubblicato su") || line.Contains("in ascolto delle richieste"))) return;
            AddTrace(Symbol(line), line);
        }

        private void AddTrace(char sym, string text)
        {
            string time = DateTime.Now.ToString("HH:mm:ss.fff");
            lock (_traceText) _traceText.AppendLine($"{time}  {sym}  {text}");
            Dispatcher.UIThread.Post(() =>
            {
                var color = sym switch { '▶' => TSend, '◀' => TRecv, '✓' => TOk, '✗' => TErr, _ => TMuted };
                var tb = new TextBlock { FontFamily = Mono, FontSize = 12, LineHeight = 19, TextWrapping = TextWrapping.NoWrap };
                tb.Inlines = new Avalonia.Controls.Documents.InlineCollection
                {
                    new Avalonia.Controls.Documents.Run(time) { Foreground = TMuted },
                    new Avalonia.Controls.Documents.Run("  " + sym + "  ") { Foreground = color, FontWeight = FontWeight.Bold },
                    new Avalonia.Controls.Documents.Run(text) { Foreground = sym is '✓' or '✗' ? color : TText },
                };
                _traceLines.Children.Add(tb);
                if (_traceLines.Children.Count > 400) _traceLines.Children.RemoveAt(0);
                _traceScroll.ScrollToEnd();
            });
        }

        /// <summary>Il segno della riga, dal suo contenuto.</summary>
        private static char Symbol(string l)
        {
            string s = l.ToLowerInvariant();
            // «RAGGIUNGIBILE (…, un servizio non risponde)»: conta l'esito, non il servizio di prova muto
            if (s.Contains(": raggiungibile (")) return '✓';
            if (s.Contains("non raggiungibil") || s.Contains("non riuscit") || s.Contains("rifiut") || s.Contains("nessuna risposta") ||
                s.Contains("non risponde") || s.Contains("non trovato") || s.Contains("errore") || s.Contains("scaduto") || s.Contains("annullat") ||
                s.Contains("non si è aggiornato") || s.Contains("non coincide") || s.Contains("non è questo programma")) return '✗';
            if (s.Contains("riuscit") || s.Contains(": sì") || s.Contains("raggiungibile (") || s.Contains("aggiornato alla") ||
                s.Contains("collegato a") || s.Contains("coincide") || s.Contains("uso la porta") || s.Contains("cifrato")) return '✓';
            if (s.Contains("candidati dell'altro") || s.Contains("visto come") || s.Contains("trovato") || s.Contains("ha aperto") ||
                s.Contains("ricevut") || s.Contains("risposta") || s.Contains("aggiornato ") || (s.StartsWith("mqtt") && s.Contains(" a "))) return '◀';
            if (s.Contains("consegnat") || s.Contains("chiedo") || s.Contains("richiesta") || s.Contains("offerta") || s.Contains("mi collego") ||
                s.Contains("provo") || s.Contains("apro ") || s.Contains("aperta sul router") || s.Contains("propone")) return '▶';
            return '·';
        }

        // =================================================================== collegamento

        private void Overlay(string title, string text, params (string label, bool accent, Action action)[] buttons)
        {
            _overlayTitle.Text = title;
            _overlayText.Text = text;
            _trace.IsVisible = _tracing;
            _overlayButtons.Children.Clear();
            foreach (var (label, accent, action) in buttons)
            {
                var b = Ui.Btn(label, accent);
                b.MinWidth = 110;
                b.Click += (_, _) => action();
                _overlayButtons.Children.Add(b);
            }
            _overlay.IsVisible = true;
        }

        // (miglioria di Claude) tentativi di collegamento in corso (per non ripartire due volte da «Collegati»)
        private int _connecting;

        /// <summary>
        /// (miglioria di Claude) «Collegati» su un PC che ha già la sua finestra aperta: se lì il collegamento è finito,
        /// non riuscito o in attesa del PC remoto, si riparte subito. Prima il clic portava solo in primo piano la
        /// finestra (ridotta a icona o dietro le altre non si vedeva nulla) e nel registro non restava traccia: dal PC
        /// dello studio di IW2DNI il mini PC sembrava irraggiungibile per ore.
        /// </summary>
        public void ReconnectIfIdle()
        {
            if (_ended || Volatile.Read(ref _connecting) > 0) return;
            if (_session is { IsClosed: false }) return;
            SessionLog.Write($"SESSIONE {Identity.Format(_number)}: la finestra era già aperta ma senza collegamento: mi ricollego");
            _ = ConnectAsync();
        }

        /// <param name="quiet">true = tentativo dopo il riavvio: in caso di errore non mostra nulla e restituisce false</param>
        private async Task<bool> ConnectAsync(bool quiet = false)
        {
            Interlocked.Increment(ref _connecting);
            try { return await ConnectCoreAsync(quiet); }
            finally { Interlocked.Decrement(ref _connecting); }
        }

        private async Task<bool> ConnectCoreAsync(bool quiet)
        {
            if (!quiet) _rebootCts?.Cancel();
            _cts.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            string who = (_alias.Length > 0 ? _alias + " · " : "") + Identity.Format(_number);
            if (quiet) _overlayText.Text = L.T("Il PC remoto è tornato in linea: mi ricollego…");
            else Overlay(L.T("Collegamento a ") + who, L.T("Avvio…"), (L.T("Annulla"), false, Disconnect));
            StartTrace();
            AddTrace('▶', "COLLEGAMENTO a " + Identity.Format(_number));
            try
            {
                var link = await _peer.ConnectAsync(_number, msg => Dispatcher.UIThread.Post(() => { if (!ct.IsCancellationRequested) _overlayText.Text = msg; }), ct);
                AddTrace('✓', "COLLEGAMENTO canale cifrato aperto con " + Identity.Format(_number));
                _tracing = false;
                if (ct.IsCancellationRequested) { link.Dispose(); return false; }
                var s = new ViewerSession(_peer, link);
                _session = s;
                _view.Session = s;
                _view.DragOutEnabled = () => !Platform.IsMobile && _session?.PeerHas("dragout") == true;
                if (_view.DrawMode) { _view.DrawMode = false; _drawBtn.IsChecked = false; }
                s.StateChanged += () => Dispatcher.UIThread.Post(() => OnState(s));
                s.PasswordRequested += c => Dispatcher.UIThread.Post(() => AskPassword(s, c));
                s.MonitorsChanged += () => Dispatcher.UIThread.Post(() => OnMonitors(s));
                s.FrameReady += () =>
                {
                    if (Interlocked.Exchange(ref _framePosted, 1) == 1) return;
                    Dispatcher.UIThread.Post(() => { Interlocked.Exchange(ref _framePosted, 0); _view.UpdateImage(); CheckResolution(s); }, DispatcherPriority.Render);
                };
                s.CursorMoved += () => Dispatcher.UIThread.Post(() => _view.InvalidateVisual());
                s.NoteChanged += () => Dispatcher.UIThread.Post(() =>
                {
                    ShowNote(s.Note);
                    // schermata nera per la UAC e servizio assente: si offre di installarlo
                    // (miglioria di Claude) anche con la sessione scollegata da Desktop remoto (RDP) il servizio risolve
                    if (s.RemoteService != 1 && s.PeerOs.Contains("Windows") && (s.Note.Contains("UAC") || s.Note.Contains("RDP") || DateTime.UtcNow - _rebootAskedAt < TimeSpan.FromSeconds(30)))
                        SetNoteAction(L.T("Installa il servizio sul PC remoto…"), AskInstallService);
                });
                s.AccessChanged += () => Dispatcher.UIThread.Post(() => OnAccessChanged(s));
                s.OthersChanged += list => Dispatcher.UIThread.Post(() => OnOthers(s, list));
                _others = new();
                _lastLocalInput = DateTime.UtcNow;
                _idleCloseAt = null;
                s.TransferChanged += t => Dispatcher.UIThread.Post(() => OnTransfer(t));
                _sessionStartedAt = DateTime.UtcNow;
                // (miglioria di Claude) appunti: scelta ricordata per questo PC
                s.ClipShare = !_peer.S.ClipShareOff.Contains(_number);
                if (_clipBtn.IsChecked != s.ClipShare) _clipBtn.IsChecked = s.ClipShare;
                _resNoticeShown = false;
                _remoteFilesSeen = false;
                s.RemoteFilesChanged += (count, bytes, first) => Dispatcher.UIThread.Post(() => AutoFetch(s, count, bytes, first));
                s.FilesReceived += (folder, items, onClip) => Dispatcher.UIThread.Post(async () =>
                {
                    // arrivati da un trascinamento portato fuori dalla finestra: vanno dove è stato lasciato
                    var place = _dropPlace;
                    if (place != null && Environment.TickCount64 - _dropPlaceAt < 180_000)
                    {
                        _dropPlace = null;
                        string? target = null;
                        try { target = await place; } catch { }
                        if (target != null)
                        {
                            var moved = await Task.Run(() => DropPlace.MoveInto(items, target));
                            SessionLog.Write($"TRASCINAMENTO {moved.Count} elementi messi in {target}");
                            bool clip2 = false;
                            try { if (Platform.Clipboard != null) clip2 = await Platform.Clipboard.SetFilesAsync(moved, false); } catch { }
                            if (clip2) { _exchangedFiles = new List<string>(moved); _localClipFiles = new List<string>(moved); }
                            ShowNote((moved.Count == 1 ? L.T("1 elemento ricevuto") : L.F("{0} elementi ricevuti", moved.Count)) + L.F(" in {0}", target) + ".", true, target);
                            return;
                        }
                    }
                    if (onClip) { _exchangedFiles = new List<string>(items); _localClipFiles = new List<string>(items); }
                    ShowNote((items.Count == 1 ? L.T("1 elemento ricevuto") : L.F("{0} elementi ricevuti", items.Count)) + L.F(" in {0}", folder) +
                             (onClip ? (Platform.IsMobile ? "." : L.T(": sono negli appunti, incollali con Ctrl+V dove vuoi.")) : "."), true);
                });
                s.TunnelMessage += m => Dispatcher.UIThread.Post(() => ShowNote(m));
                // (miglioria di Claude) il mouse non comanda il PC remoto: perché, e se serve il servizio lo si propone
                s.InputProblem += why => Dispatcher.UIThread.Post(() =>
                {
                    ShowNote(why, true);
                    if (s.RemoteService != 1 && why.Contains("UAC")) SetNoteAction(L.T("Installa il servizio sul PC remoto…"), AskInstallService);
                });
                s.WindowsListed += l => Dispatcher.UIThread.Post(() => ShowRemoteWindows(l));
                s.OpenMonitorRequested += i => Dispatcher.UIThread.Post(() => { if (!IsExtraWindow) ExtraWindowRequested?.Invoke(i); });
                s.PrintArrived += (pdf, err) => Dispatcher.UIThread.Post(() =>
                    ShowNote(err.Length == 0 ? L.F("Stampa dal PC remoto mandata alla stampante di qua ({0}).", System.IO.Path.GetFileName(pdf))
                                             : L.F("Stampa dal PC remoto non stampata ({0}): il PDF è in {1}", err, System.IO.Path.GetDirectoryName(pdf) ?? ""), true,
                             System.IO.Path.GetDirectoryName(pdf)));
                s.ChatReceived += t => Dispatcher.UIThread.Post(() =>
                {
                    _chat?.Add(false, t);
                    if (_chat?.IsVisible == true) return;
                    _chatUnread++;
                    _chatBtn.Content = L.T("Chat") + $" ({_chatUnread})";
                    ToggleChat(true);
                });
                s.DriveChanged += (on, where) => Dispatcher.UIThread.Post(() =>
                    ShowNote(on ? L.F("Cartella condivisa: sul PC remoto è il disco {0}.", where)
                        : where.Length > 0 ? L.T("Cartella non montata sul PC remoto: ") + where + "." : L.T("Cartella condivisa tolta.")));
                s.Closed += reason => Dispatcher.UIThread.Post(() => OnClosed(s, reason));
                _overlayText.Text = L.T("Collegato con cifratura AES-256. Attendo che l'altro PC risponda…");
                s.Run(ct);
                return true;
            }
            catch (OperationCanceledException) { _tracing = false; }
            catch (PeerException ex) { AddTrace('✗', "COLLEGAMENTO non riuscito: " + ex.Message); _tracing = false; if (!quiet) Failed(ex.Message); }
            catch (Exception ex)
            {
                ErrorLog.Write(ex.ToString());
                _tracing = false;
                if (!quiet) Failed(L.T("Collegamento non riuscito: ") + ex.Message);
            }
            return false;
        }

        // ------------------------------------------------------------------ password dell'accesso senza conferma

        private void AskPassword(ViewerSession s, PasswordChallenge c)
        {
            if (s != _session) return;
            var box = new TextBox { PasswordChar = '•', Watermark = L.T("Password"), MinWidth = 240 };
            var remember = new CheckBox { Content = L.T("Ricorda per questo PC"), IsChecked = true };
            void Submit()
            {
                string pw = box.Text ?? "";
                if (pw.Length == 0) return;
                _overlayButtons.Children.Clear();
                _overlayText.Text = L.T("Controllo la password…");
                _ = s.AnswerPasswordAsync(c, pw, remember.IsChecked == true);
            }
            Overlay(L.T("Password richiesta"),
                c.Message.Length > 0 ? c.Message : L.T("Questo PC chiede una password per entrare senza conferma. Con «Chiedi a chi è al PC» decide invece la persona davanti al PC remoto."),
                (L.T("Chiedi a chi è al PC"), false, () => { _overlayButtons.Children.Clear(); _overlayText.Text = L.T("Attendo…"); _ = s.AnswerPasswordAsync(c, null, false); }),
                (L.T("Entra"), true, Submit));
            _overlayButtons.Children.Insert(0, new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { box, remember } });
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Submit(); };
            box.AttachedToVisualTree += (_, _) => box.Focus();
        }

        // ------------------------------------------------------------------ riavvio del PC remoto

        private void AskReboot()
        {
            var s = _session;
            if (s == null || s.State != AcceptState.Accepted) return;
            string who = (_alias.Length > 0 ? _alias + " · " : "") + Identity.Format(_number);
            Overlay(L.T("Riavviare il PC remoto?"),
                L.F("{0} verrà riavviato: i programmi aperti lì si chiudono senza salvare. Appena il PC torna in linea mi ricollego da solo.", who),
                (L.T("Riavvia"), true, () =>
                {
                    _overlay.IsVisible = false;
                    _rebootAskedAt = DateTime.UtcNow;
                    SessionLog.Write($"RIAVVIO chiesto al PC remoto {Identity.Format(_number)}");
                    s.Reboot();
                    ShowNote(L.T("Riavvio chiesto: aspetto che il PC remoto si spenga…"));
                }),
                (L.T("Annulla"), false, () => { _overlay.IsVisible = false; _view.Focus(); }));
        }

        /// <summary>
        /// Collegamento caduto per la rete (non chiuso dall'altro PC): ci si ricollega da soli senza dover premere
        /// «Ricollegati». (miglioria di Claude) Non più 6 tentativi in 3 minuti: si continua per 30 minuti con pause
        /// sempre più lunghe (fino a 30 s), e appena il dispositivo ritrova una rete (Wi-Fi o dati mobili) si riprova subito.
        /// </summary>
        private async Task AutoReconnectAsync(string reason)
        {
            _rebootCts?.Cancel();
            var cts = new CancellationTokenSource();
            _rebootCts = cts;
            SessionLog.Write($"SESSIONE con {Identity.Format(_number)} caduta ({reason}): mi ricollego da solo");
            int[] waits = { 2, 5, 10, 20, 30 };
            var until = DateTime.UtcNow.AddMinutes(30);
            var netBack = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnNet() => netBack.TrySetResult(true);
            Platform.NetworkChanged += OnNet;
            long lastTicks = 0;        // (miglioria di Claude) ultimo indirizzo visto sui broker
            bool waitLight = false;
            try
            {
                for (int i = 0; DateTime.UtcNow < until && !cts.IsCancellationRequested; i++)
                {
                    int left = Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
                    Overlay(L.T("Collegamento caduto"), L.F("{0} · mi ricollego da solo (tentativo {1}, continuo ancora per {2} min)…", reason, i + 1, left),
                        (L.T("Annulla"), false, () => { cts.Cancel(); Disconnect(); }));
                    var delay = Task.Delay(TimeSpan.FromSeconds(waits[Math.Min(i, waits.Length - 1)]), cts.Token);
                    try { await Task.WhenAny(delay, netBack.Task); } catch { }
                    if (cts.IsCancellationRequested) return;
                    if (netBack.Task.IsCompleted)
                    {
                        SessionLog.Write("SESSIONE la rete è tornata o è cambiata: riprovo subito");
                        netBack = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        try { await Task.Delay(1500, cts.Token); } catch { return; }      // il tempo di avere un indirizzo
                    }
                    // (miglioria di Claude) dopo i primi tentativi si guarda prima sui broker: il PC remoto ripubblica il suo
                    // indirizzo ogni 3 minuti; se tace da più di 7 è spento, bloccato o senza rete e i tentativi completi
                    // (router, porte, collegamento inverso, relè) non servono: si passa all'attesa leggera. Il 27/12 il mini PC
                    // di IW2DNI si era fermato e il PC dello studio ha ripetuto tutto per 30 minuti, poi si è arreso.
                    if (i >= 2)
                    {
                        Announce? seen = null;
                        try { seen = await ViewerRendezvous.LookupAsync(_number, _peer.S.MqttBrokers, null, cts.Token); }
                        catch (OperationCanceledException) { return; }
                        catch { }
                        if (seen == null || seen.Age > TimeSpan.FromMinutes(7))
                        {
                            lastTicks = Math.Max(lastTicks, seen?.Ticks ?? 0);
                            waitLight = true;
                            break;
                        }
                        lastTicks = Math.Max(lastTicks, seen.Ticks);
                    }
                    if (await ConnectAsync(true)) { if (_rebootCts == cts) _rebootCts = null; SessionLog.Write($"SESSIONE ricollegata da sola al tentativo {i + 1}"); return; }
                }
            }
            finally { Platform.NetworkChanged -= OnNet; }
            if (cts.IsCancellationRequested) return;
            // (miglioria di Claude) non ci si arrende dopo 30 minuti: si aspetta che il PC remoto torni in linea
            if (!waitLight) SessionLog.Write("SESSIONE ricollegamento automatico non riuscito in 30 minuti: aspetto che il PC remoto si rifaccia vivo");
            await WaitForPeerAsync(cts, reason, lastTicks);
        }

        /// <summary>
        /// (miglioria di Claude) Attesa leggera del PC remoto spento, bloccato o senza rete: si guardano soltanto i broker
        /// (ogni 15 s nei primi 10 minuti, poi ogni minuto) e ci si ricollega appena il PC ripubblica il suo indirizzo,
        /// senza ricerca del router, porte nuove, collegamento inverso o relè a ogni giro. Dura al massimo 24 ore, o
        /// finché si chiude la finestra o si preme «Riprova ora».
        /// </summary>
        /// <param name="sinceTicks">ora dell'ultimo indirizzo già visto: conta solo uno più nuovo</param>
        private async Task WaitForPeerAsync(CancellationTokenSource cts, string reason, long sinceTicks)
        {
            var ct = cts.Token;
            var start = DateTime.UtcNow;
            var until = start.AddHours(24);
            var retryNow = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var lastTry = DateTime.MinValue;
            SessionLog.Write($"SESSIONE {Identity.Format(_number)} non risponde: aspetto che torni in linea (guardo solo i broker)");
            try
            {
                while (DateTime.UtcNow < until && !ct.IsCancellationRequested)
                {
                    Announce? a = null;
                    try { a = await ViewerRendezvous.LookupAsync(_number, _peer.S.MqttBrokers, null, ct); }
                    catch (OperationCanceledException) { return; }
                    catch { }
                    if (ct.IsCancellationRequested) return;
                    bool forced = retryNow.Task.IsCompleted;
                    if (forced) retryNow = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    bool back = a != null && a.Ticks > sinceTicks;
                    if (forced || (back && DateTime.UtcNow - lastTry > TimeSpan.FromMinutes(2)))
                    {
                        lastTry = DateTime.UtcNow;
                        if (back) SessionLog.Write($"SESSIONE {Identity.Format(_number)} è di nuovo in linea: mi ricollego");
                        if (await ConnectAsync(true))
                        {
                            if (_rebootCts == cts) _rebootCts = null;
                            SessionLog.Write($"SESSIONE ricollegata da sola dopo {Since(DateTime.UtcNow - start)} di attesa");
                            return;
                        }
                        if (ct.IsCancellationRequested) return;
                        if (a != null) sinceTicks = Math.Max(sinceTicks, a.Ticks);     // stesso indirizzo: si aspetta il prossimo
                    }
                    string last = a == null ? L.T("nessun segnale sui broker") : L.F("ultimo segnale {0} fa", Since(a.Age));
                    var tcs = retryNow;
                    Overlay(L.T("In attesa del PC remoto"),
                        (reason.Length > 0 ? reason + "\n" : "") +
                        L.F("Il PC remoto non risponde ({0}): forse è spento, bloccato o senza internet. Mi ricollego da solo appena torna in linea.", last),
                        (L.T("Riprova ora"), true, () => { tcs.TrySetResult(true); }),
                        (L.T("Chiudi"), false, () => { cts.Cancel(); Disconnect(); }));
                    var delay = Task.Delay(TimeSpan.FromSeconds(DateTime.UtcNow - start < TimeSpan.FromMinutes(10) ? 15 : 60), ct);
                    try { await Task.WhenAny(delay, retryNow.Task); } catch { }
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { ErrorLog.Write(ex.ToString()); }
            if (ct.IsCancellationRequested || _ended) return;
            SessionLog.Write("SESSIONE il PC remoto non è tornato in linea in 24 ore");
            Overlay(L.T("Collegamento terminato"), reason + "\n" + L.T("Ricollegamento automatico non riuscito."),
                (L.T("Ricollegati"), true, () => _ = ConnectAsync()), (L.T("Chiudi"), false, Disconnect));
        }

        /// <summary>(miglioria di Claude) Durata breve con unità che si capiscono in ogni lingua.</summary>
        private static string Since(TimeSpan t) =>
            t.TotalMinutes < 1 ? "< 1 min" : t.TotalMinutes < 120 ? $"{(int)t.TotalMinutes} min" : $"{(int)t.TotalHours} h";

        /// <summary>Dopo il riavvio: controlla sui broker ogni 15 s (per 10 minuti) e si ricollega appena il PC ripubblica l'indirizzo.</summary>
        private async Task WaitRebootAsync(bool update = false, string? customTitle = null, string? customText = null)
        {
            string title = customTitle ?? (update ? L.T("Il PC remoto si aggiorna") : L.T("Riavvio in corso"));
            string text = customText ?? (update ? L.T("Il PC remoto installa la nuova versione: mi ricollego appena torna") : L.T("Riavvio in corso, mi ricollego appena torna"));
            _rebootCts?.Cancel();
            var cts = new CancellationTokenSource();
            _rebootCts = cts;
            var ct = cts.Token;
            var until = DateTime.UtcNow.AddMinutes(update ? 5 : 10);
            Overlay(title, text + "…", (L.T("Annulla"), false, Disconnect));
            long beforeTicks = 0;
            try
            {
                // indirizzo di prima del riavvio (o nessuno, se il PC l'ha già tolto chiudendosi)
                var before = await ViewerRendezvous.LookupAsync(_number, _peer.S.MqttBrokers, null, ct);
                beforeTicks = before?.Ticks ?? 0;
                int attempt = 0;
                while (DateTime.UtcNow < until)
                {
                    await Task.Delay(TimeSpan.FromSeconds(update ? 5 : 15), ct);
                    attempt++;
                    int left = Math.Max(0, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
                    _overlayText.Text = L.F("{0} (controllo n. {1}, ancora {2} min)…", text, attempt, left);
                    var a = await ViewerRendezvous.LookupAsync(_number, _peer.S.MqttBrokers, null, ct);
                    if (a == null || a.Ticks <= beforeTicks || a.Age > TimeSpan.FromMinutes(5)) continue;
                    if (await ConnectAsync(true)) { _rebootCts = null; return; }
                    if (ct.IsCancellationRequested) return;
                    _overlayTitle.Text = title;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { ErrorLog.Write(ex.ToString()); }
            if (ct.IsCancellationRequested || _ended) return;
            // (miglioria di Claude) un riavvio con gli aggiornamenti di Windows può durare più di 10 minuti: non ci si
            // arrende, si continua con l'attesa leggera finché il PC non ripubblica il suo indirizzo
            SessionLog.Write($"SESSIONE {Identity.Format(_number)} non ancora tornato dopo {(update ? 5 : 10)} minuti: continuo ad aspettarlo");
            await WaitForPeerAsync(cts, L.F("Dopo {0} minuti il PC remoto non risulta ancora in linea.", (update ? 5 : 10)), beforeTicks);
        }

        private void Failed(string why)
        {
            Overlay(L.T("Collegamento non riuscito"), why, (L.T("Riprova"), true, () => _ = ConnectAsync()), (L.T("Chiudi"), false, Disconnect));
            _trace.IsVisible = _traceLines.Children.Count > 0;    // il registro resta: si vede dove si è fermato
        }

        private void OnState(ViewerSession s)
        {
            if (s != _session) return;
            switch (s.State)
            {
                case AcceptState.Waiting:
                    Overlay(L.T("In attesa di conferma"), L.T("Sull'altro PC è comparsa la richiesta: aspetto che l'utente accetti (al massimo un minuto)…"), (L.T("Annulla"), false, Disconnect));
                    break;
                case AcceptState.Accepted:
                    _overlay.IsVisible = false;
                    _radio.IsVisible = s.PeerHasTrx && s.InputAllowed;
                    if (IsExtraWindow && s.AudioOn) s.SetAudio(false);    // l'audio resta nella prima finestra
                    _audio.IsChecked = s.AudioOn && !IsExtraWindow;
                    _mic.IsVisible = s.PeerHas("mic");
                    _codec.IsVisible = !Platform.IsMobile && Ffmpeg.Path != null && s.PeerCaps.Length > 0;
                    _tunnelBtn.IsVisible = s.PeerHas("tunnel") && s.InputAllowed;
                    if (_tunnelBtn.IsVisible) StartSavedTunnels(s);
                    _fitRes.IsVisible = s.PeerHas("res") && s.InputAllowed;
                    if (_mic.IsVisible && _peer.S.SendMic && !s.MicOn) _mic.IsChecked = true;
                    if (_fitRes.IsVisible && _peer.S.FitResolution)
                    {
                        _lastResize = (0, 0);
                        if (_fitRes.IsChecked == true) SendResize(); else _fitRes.IsChecked = true;
                    }
                    HistoryChanged?.Invoke();
                    RefreshTitle();
                    _view.Focus();
                    _ = s.PushClipboardNowAsync("inizio della sessione");      // (miglioria di Claude) il testo copiato prima di collegarsi
                    string verWarn = AppVersion.Compare(s.PeerVersion);
                    if (!s.InputAllowed) ShowNote(L.T("L'altro PC ha concesso solo la visione: mouse, tastiera e file non arrivano."));
                    else if (verWarn.Length > 0) ShowNote(verWarn);
                    else if (Platform.IsMobile) ShowNote(_peer.S.TouchInput.IsDirect
                        ? L.T("Tocco diretto: si clicca dove tocchi. Due dita: rotella; allargale per ingrandire. Gesti e tasti: pulsante «Gesti».")
                        : L.T("Il dito fa da touchpad. Gesti, tempi e velocità si cambiano col pulsante «Gesti»; due dita allargate = zoom."));
                    break;
                case AcceptState.Rejected:
                    Overlay(L.T("Collegamento rifiutato"), s.StateText.Length > 0 ? s.StateText : L.T("L'utente dell'altro PC non ha accettato."), (L.T("Riprova"), true, () => _ = ConnectAsync()), (L.T("Chiudi"), false, Disconnect));
                    break;
                case AcceptState.Busy:
                case AcceptState.Disabled:
                    Overlay(L.T("Collegamento non possibile"), s.StateText, (L.T("Riprova"), true, () => _ = ConnectAsync()), (L.T("Chiudi"), false, Disconnect));
                    break;
            }
        }

        private void OnMonitors(ViewerSession s)
        {
            if (s != _session) return;
            _updatingMonitors = true;
            var items = s.Monitors.Select((m, i) => m.Label(i)).ToList();
            if (s.Monitors.Count > 1) items.Add(L.T("Tutti gli schermi"));
            _monitor.ItemsSource = items;
            _monitor.IsVisible = items.Count > 1;
            _monitor.SelectedIndex = s.SelectedMonitor < 0 ? items.Count - 1 : Math.Min(s.SelectedMonitor, items.Count - 1);
            _monitor.IsEnabled = s.Monitors.Count > 1;
            _moreMon.IsVisible = !Platform.IsMobile && s.Monitors.Count > 1;
            _updatingMonitors = false;
            if (IsExtraWindow && !_startMonitorDone && StartMonitor < s.Monitors.Count)
            {
                _startMonitorDone = true;
                if (s.SelectedMonitor != StartMonitor) s.SelectMonitor(StartMonitor);
            }
        }

        private void OnClosed(ViewerSession s, string reason)
        {
            if (s != _session) return;
            StopRecording();
            HistoryChanged?.Invoke();
            if (_ended) return;
            if (s.RebootRequested) { _ = WaitRebootAsync(); return; }
            if (s.UpdateRequested) { _ = WaitRebootAsync(true); return; }
            // (miglioria di Claude) il PC remoto ha avvisato che Windows si spegne o si riavvia: si aspetta che torni
            if (s.GoingDown) { _ = WaitRebootAsync(false, L.T("Il PC remoto si spegne o si riavvia"), L.T("Windows si spegne o si riavvia sul PC remoto: mi ricollego appena torna")); return; }
            if (s.Dropped && s.State == AcceptState.Accepted) { _ = AutoReconnectAsync(reason); return; }
            if (s.ServiceInstallRequested) { _ = WaitRebootAsync(true, L.T("Il PC remoto installa il servizio"), L.T("IP-DESK-CTRL si riavvia sul PC remoto con l'accesso completo: mi ricollego appena torna")); return; }
            if (s.State == AcceptState.Accepted || s.State == AcceptState.Waiting)
                Overlay(L.T("Collegamento terminato"), reason, (L.T("Ricollegati"), true, () => _ = ConnectAsync()), (L.T("Chiudi"), false, Disconnect));
        }
    }
}

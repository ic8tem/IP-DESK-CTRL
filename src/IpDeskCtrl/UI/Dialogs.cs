using System;
using System.Linq;
using System.IO;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using IpDeskCtrl.Core;

namespace IpDeskCtrl.UI
{
    /// <summary>Dialoghi, mostrati dalla shell come finestre (PC) o riquadri sopra l'app (Android).</summary>
    public static class Dialogs
    {
        /// <summary>Richiesta di collegamento in arrivo: accetta o rifiuta (60 s, poi rifiuto automatico).</summary>
        public static IDialogHandle Incoming(IncomingInfo info, bool allowInputDefault, Action<IncomingDecision> decided)
        {
            string who = (info.Alias.Length > 0 ? info.Alias + " · " : "") + Identity.Format(info.Number);
            var input = new CheckBox { Content = L.T("Consenti mouse, tastiera, appunti e file"), IsChecked = allowInputDefault };
            var always = new CheckBox { Content = L.T("Non chiedere più per questo numero (accesso senza conferma)") };
            var countdown = Ui.Sub("", 12);
            var accept = Ui.Btn(L.T("Accetta"), true);
            var reject = Ui.Btn(L.T("Rifiuta"));
            accept.MinWidth = 120; reject.MinWidth = 120;
            string details = L.F("{0}{1} · versione {2}\n", (info.PcName.Length > 0 ? info.PcName + " · " : ""), info.Os, AppVersion.Parse(info.Version).version) +
                             L.F("Impronta della chiave: {0}", info.Fingerprint) + (info.Known ? L.T(" (già vista in passato)") : L.T(" (prima volta)"));
            var content = Ui.Col(12,
                Ui.H1(L.T("Richiesta di collegamento")),
                new TextBlock
                {
                    Text = info.Observer
                        ? L.F("{0} vuole collegarsi a questo PC insieme a {1}, che lo sta già comandando: potrete comandarlo tutti e due.", who, Identity.Format(info.Controller))
                        : L.F("{0} vuole vedere lo schermo di questo {1}.", who, (Platform.IsMobile ? L.T("dispositivo") : "PC")),
                    TextWrapping = TextWrapping.Wrap, FontSize = 15
                },
                Ui.Sub(details, 12),
                input, always,
                Ui.Row(10, reject, accept),
                countdown);

            var h = Shell.Current.ShowDialog(L.T("IP-DESK-CTRL · richiesta di collegamento"), content, 500, true);
            bool done = false;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            void Decide(IncomingDecision d)
            {
                if (done) return;
                done = true;
                timer.Stop();
                decided(d);
                h.Close();
            }
            accept.Click += (_, _) => Decide(new IncomingDecision(true, input.IsChecked == true, always.IsChecked == true));
            reject.Click += (_, _) => Decide(new IncomingDecision(false, false, false));
            int left = 60;
            timer.Tick += (_, _) =>
            {
                left--;
                countdown.Text = L.F("Rifiuto automatico tra {0} s", left);
                if (left <= 0) Decide(new IncomingDecision(false, false, false));
            };
            timer.Start();
            h.Closed += () => timer.Stop();
            return h;
        }

        /// <summary>Riquadro mentre questo PC è comandato da un altro.</summary>
        public static Control Controlled(HostSession hs, string who, bool forceFull = false) =>
            Controlled(who, hs.InputAllowed, on => hs.Node.SetIncomingInput(on),
                () =>
                {
                    // (miglioria di Claude) 31/12/2026: in sottofondo e tutte insieme, così una sessione appesa non blocca la finestra
                    string why = L.T("chiuso dall'utente dell'altro PC");
                    var node = hs.Node;
                    _ = System.Threading.Tasks.Task.Run(() => { node.CloseIncoming(why); hs.Close(why); });
                },
                () =>
                {
                    if (hs.IsClosed) return null;
                    int obs = hs.Node.Observers.Count;
                    return L.T("da ") + HostSession.Duration(DateTime.UtcNow - hs.Started) + " · " + hs.Route + (obs > 0 ? L.F(" · altri {0} collegati", obs) : "");
                }, forceFull);

        /// <summary>
        /// (miglioria di Claude) Il riquadro «Questo PC è comandato da…» per qualsiasi sessione: anche quelle del servizio
        /// di Windows, che prima non lo mostravano. <paramref name="status"/> = riga sotto il titolo (null = sessione finita).
        /// </summary>
        public static Control Controlled(string who, bool inputAllowed, Action<bool> setInput, Action disconnect, Func<string?> status, bool forceFull = false)
        {
            var input = new CheckBox { Content = L.T("Mouse e tastiera"), IsChecked = inputAllowed };
            input.IsCheckedChanged += (_, _) => setInput(input.IsChecked == true);
            var stop = Ui.Btn(L.T("Disconnetti"), true);
            stop.Click += (_, _) => disconnect();
            var time = Ui.Sub("", 12);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += (_, _) =>
            {
                string? st = status();
                if (st == null) { timer.Stop(); return; }
                time.Text = st;
            };
            timer.Start();
            // (miglioria di Claude) «–» riduce il riquadro a una riga sola; un clic sulla riga lo riapre.
            // Il riquadro si trascina dove si vuole (Shell.ShowCorner) e ricorda posizione e riduzione.
            var shrink = new Button { Content = "–", Padding = new Thickness(8, 0), MinWidth = 0, VerticalAlignment = VerticalAlignment.Top };
            ToolTip.SetTip(shrink, L.T("Riduci a una riga"));
            var title = new TextBlock { Text = L.T("Questo PC è comandato da ") + who, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            var head = new DockPanel();
            DockPanel.SetDock(shrink, Dock.Right);
            head.Children.Add(shrink);
            head.Children.Add(title);
            var full = Ui.Col(6, head, time, Ui.Row(10, input, stop));
            // ridotto: la scritta resta trascinabile, il «+» lo riapre
            var grow = new Button { Content = "+", Padding = new Thickness(8, 0), MinWidth = 0 };
            ToolTip.SetTip(grow, L.T("Allarga"));
            var small = Ui.Row(8, new TextBlock { Text = "● " + L.F("Comandato da {0}", who), FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, grow);
            var border = new Border
            {
                Background = Themes.B(Themes.Current.Panel),
                BorderBrush = Themes.B(Themes.Current.Tx),
                BorderThickness = new Thickness(2)
            };
            ToolTip.SetTip(border, L.T("Trascinalo dove vuoi tenendo premuto il tasto sinistro"));
            void Show(bool s)
            {
                border.Padding = s ? new Thickness(4, 2) : new Thickness(14, 10);
                border.Child = s ? small : full;
            }
            shrink.Click += (_, _) => { Shell.CornerSmall = true; Shell.CornerSmallChanged?.Invoke(true); Show(true); };
            grow.Click += (_, _) => { Shell.CornerSmall = false; Shell.CornerSmallChanged?.Invoke(false); Show(false); };
            if (forceFull) { Shell.CornerSmall = false; Shell.CornerSmallChanged?.Invoke(false); }
            Show(Shell.CornerSmall);
            return border;
        }

        public static void About(Identity? me)
        {
            string notices = Read("notices/THIRD-PARTY-NOTICES.txt");
            var text = new TextBox { Text = notices, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, FontSize = 12, Height = 260 };
            var log = Ui.Btn(L.T("Apri il registro delle sessioni"));
            log.Click += (_, _) => MainView.OpenPath(SessionLog.FilePath);
            log.IsVisible = !Platform.IsMobile;
            var share = Ui.Btn(L.T("Condividi il registro"));
            share.IsVisible = Platform.ShareText != null;
            share.Click += (_, _) =>
            {
                string text = "";
                try
                {
                    text = System.IO.File.Exists(SessionLog.FilePath) ? System.IO.File.ReadAllText(SessionLog.FilePath) : "";
                    string err = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(SessionLog.FilePath) ?? "", "errori.log");
                    if (System.IO.File.Exists(err)) text += "\n\n===== errori.log =====\n" + System.IO.File.ReadAllText(err);
                }
                catch (Exception ex) { text = L.T("Registro non leggibile: ") + ex.Message; }
                if (text.Length > 200_000) text = "…" + text[^200_000..];
                Platform.ShareText?.Invoke(L.T("IP-DESK-CTRL ") + AppVersion.Text + L.T(" · registro"), text.Length > 0 ? text : L.T("(registro vuoto)"));
            };
            var support = Ui.Btn(L.T("♥ Sostieni il progetto"));
            support.Click += (_, _) => MainView.OpenPath(AppVersion.SupportUrl);
            var close = Ui.Btn(L.T("Chiudi"), true);
            var content = Ui.Col(8,
                Ui.H1(L.T("IP-DESK-CTRL ") + AppVersion.Text),
                Ui.Sub(L.T("Desktop remoto cifrato (ECDH P-256, AES-256-GCM) tra Windows, macOS, Linux, Raspberry Pi e Android, con ritrovo sui broker MQTT.")),
                Ui.Sub(L.T("Copyright (C) 2026 Costantino IC8TEM · Sezione ARI «Valle del Liri» · ccerrotta@gmail.com · ic8tem@gmail.com · www.qrz.com/db/ic8tem")),
                Ui.Sub(L.T("Software libero: GNU GPL versione 3 o successiva, senza alcuna garanzia.")),
                Ui.Sub(L.T("Gratuito e senza pubblicità: se ti è utile puoi sostenerlo su ko-fi.com/ic8tem.")),
                Ui.Sub(me == null ? "" : L.F("Numero di questo dispositivo: {0} · impronta della chiave {1} · {2}", Identity.Format(me.Number), Crypto.Fingerprint(me.PublicKey), AppVersion.Os), 12),
                text,
                Ui.Row(10, log, share, support, close));
            var h = Shell.Current.ShowDialog(L.T("Informazioni e licenze"), content, 640, false);
            close.Click += (_, _) => h.Close();
        }

        /// <summary>
        /// (miglioria di Claude) Dopo quanto si chiudono da soli i collegamenti verso altri PC senza mouse né tastiera.
        /// Chiesto a ogni avvio finché non si sceglie «Nessun limite»; poi resta nelle impostazioni.
        /// </summary>
        public static void IdleLimit(AppSettings s, Action? saved = null)
        {
            int cur = Math.Max(1, s.IdleLimitMin);
            var hours = new NumericUpDown { Minimum = 0, Maximum = 72, Increment = 1, Value = cur / 60, FormatString = "0", Width = 130 };
            var mins = new NumericUpDown { Minimum = 0, Maximum = 59, Increment = 5, Value = cur % 60, FormatString = "0", Width = 130 };
            var none = new CheckBox { Content = L.T("Nessun limite (non chiederlo più all'avvio)"), IsChecked = s.IdleNoLimit };
            void Sync() { hours.IsEnabled = mins.IsEnabled = none.IsChecked != true; }
            none.IsCheckedChanged += (_, _) => Sync();
            Sync();
            var ok = Ui.Btn(L.T("OK"), true);
            static TextBlock Lbl(string t) => new() { Text = t, VerticalAlignment = VerticalAlignment.Center };
            var content = Ui.Col(10, Ui.H1(L.T("Collegamenti inattivi")),
                Ui.Sub(L.T("Un collegamento a un altro PC si chiude da solo quando la sua finestra resta nascosta (ridotta a icona o coperta da altre finestre) per questo tempo, senza mouse, tastiera o tocco. Finché la finestra si vede non si chiude. Un minuto prima compare un avviso con «Resta collegato».")),   // (miglioria di Claude) 0.7.4
                Ui.Row(10, hours, Lbl(L.T("ore")), mins, Lbl(L.T("minuti"))),
                none,
                Ui.Sub(L.T("Si può cambiare quando vuoi in Impostazioni › «Collegamenti inattivi».")),
                Ui.Row(10, ok));
            var h = Shell.Current.ShowDialog(L.T("Collegamenti inattivi"), content, 520, false);
            ok.Click += (_, _) =>
            {
                s.IdleNoLimit = none.IsChecked == true;
                if (!s.IdleNoLimit) s.IdleLimitMin = Math.Max(1, (int)(hours.Value ?? 0) * 60 + (int)(mins.Value ?? 0));
                s.Save();
                SessionLog.Write(s.IdleNoLimit ? "IMPOSTAZIONI collegamenti inattivi: nessun limite" : $"IMPOSTAZIONI collegamenti inattivi: si chiudono dopo {s.IdleLimitMin} min senza comandi");
                saved?.Invoke();
                h.Close();
            };
        }

        private static bool _crashShown;

        /// <summary>Se l'app si è chiusa per un errore (arresto.txt), lo mostra una volta e permette di condividerlo.</summary>
        public static void LastCrash()
        {
            if (_crashShown) return;
            _crashShown = true;
            string f = System.IO.Path.Combine(DataPaths.Shared, "arresto.txt"), text;
            try { if (!System.IO.File.Exists(f)) return; text = System.IO.File.ReadAllText(f); System.IO.File.Delete(f); } catch { return; }
            var box = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, FontSize = 11, Height = 220 };
            var share = Ui.Btn(L.T("Condividi il registro"), true);
            share.IsVisible = Platform.ShareText != null;
            var close = Ui.Btn(L.T("Chiudi"));
            var content = Ui.Col(8, Ui.H1(L.T("L'app si è chiusa per un errore")),
                Ui.Sub(L.T("La volta scorsa IP-DESK-CTRL si è chiuso da solo. Manda questo dettaglio all'autore: serve per correggere l'errore.")),
                box, Ui.Row(10, share, close));
            var h = Shell.Current.ShowDialog(L.T("L'app si è chiusa per un errore"), content, 560, false);
            share.Click += (_, _) =>
            {
                string log = "";
                try { log = System.IO.File.ReadAllText(SessionLog.FilePath); if (log.Length > 60000) log = log[^60000..]; } catch { }
                Platform.ShareText?.Invoke("IP-DESK-CTRL " + AppVersion.Text + " · " + L.T("arresto"), text + "\n\n===== sessioni.log =====\n" + log);
            };
            close.Click += (_, _) => h.Close();
        }

        /// <summary>Registro degli accessi a questo PC (accessi.csv), dal più recente, con filtro e totali.</summary>
        public static void Accesses()
        {
            var all = AccessLog.Read();
            var filter = new TextBox { Watermark = "🔍 " + L.T("Cerca per numero, nome o esito") };
            var only = new CheckBox { Content = L.T("Solo i rifiutati") };
            var list = new StackPanel { Spacing = 4 };
            var sum = Ui.Sub("", 12);
            static string Dur(int s) => s >= 3600 ? $"{s / 3600} h {s % 3600 / 60:00} min" : s >= 60 ? $"{s / 60} min {s % 60:00} s" : $"{s} s";
            void Fill()
            {
                list.Children.Clear();
                string q = (filter.Text ?? "").Trim(), qd = Identity.Clean(q);
                var shown = all.Where(e => (!only.IsChecked.GetValueOrDefault() || e.Outcome == "rifiutato")
                    && (q.Length == 0 || e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Outcome.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || e.Note.Contains(q, StringComparison.OrdinalIgnoreCase) || (qd.Length > 0 && e.Number.Contains(qd)))).Take(500).ToList();
                foreach (var e in shown)
                {
                    bool ok = e.Outcome.StartsWith("accettato");
                    string who = Identity.Format(e.Number) + (e.Name.Length > 0 ? "  ·  " + e.Name : "") + (e.Os.Length > 0 ? "  ·  " + e.Os : "");
                    string when = e.Start.ToLocalTime().ToString("dd/MM/yyyy HH:mm") + (ok ? "  →  " + e.End.ToLocalTime().ToString("HH:mm") + "  (" + Dur(e.Seconds) + ")" : "");
                    string what = L.T(e.Outcome) + (e.Route.Length > 0 ? "  ·  " + e.Route : "") + (e.Note.Length > 0 ? "  ·  " + e.Note : "");
                    list.Children.Add(new Border
                    {
                        Padding = new Thickness(8, 5), CornerRadius = new CornerRadius(6),
                        Background = new SolidColorBrush(ok ? Color.FromArgb(28, 60, 180, 90) : Color.FromArgb(34, 220, 60, 60)),
                        Child = Ui.Col(1, new TextBlock { Text = (ok ? "✔ " : "✖ ") + who, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                            Ui.Sub(when, 12), Ui.Sub(what, 12)),
                    });
                }
                if (shown.Count == 0) list.Children.Add(Ui.Sub(all.Count == 0 ? L.T("Ancora nessun accesso registrato. Da questa versione ogni collegamento a questo PC viene annotato qui.") : L.T("Nessun accesso corrisponde alla ricerca.")));
                int acc = all.Count(e => e.Outcome.StartsWith("accettato")), rej = all.Count(e => e.Outcome == "rifiutato");
                long tot = all.Where(e => e.Outcome.StartsWith("accettato")).Sum(e => (long)e.Seconds);
                sum.Text = L.F("{0} accessi accettati ({1} in tutto), {2} rifiutati, da {3} PC diversi.", acc, Dur((int)Math.Min(int.MaxValue, tot)), rej, all.Select(e => e.Number).Distinct().Count());
            }
            filter.TextChanged += (_, _) => Fill();
            only.IsCheckedChanged += (_, _) => Fill();
            Fill();
            var open = Ui.Btn(L.T("Apri il file"));
            open.IsVisible = !Platform.IsMobile;
            open.Click += (_, _) => MainView.OpenPath(AccessLog.FilePath);
            var close = Ui.Btn(L.T("Chiudi"), true);
            var content = Ui.Col(8, Ui.H1(L.T("Accessi a questo PC")), sum, Ui.Row(10, filter, only),
                new ScrollViewer { Content = list, MaxHeight = 460 }, Ui.Row(10, open, close));
            var h = Shell.Current.ShowDialog(L.T("Accessi a questo PC"), content, 680, false);
            close.Click += (_, _) => h.Close();
        }

        private static string Read(string name)
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
                if (s == null) return "";
                using var r = new StreamReader(s);
                return r.ReadToEnd();
            }
            catch { return ""; }
        }
    }
}

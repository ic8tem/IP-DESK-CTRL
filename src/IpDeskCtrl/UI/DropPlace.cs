using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Core;

namespace IpDeskCtrl.UI
{
    /// <summary>
    /// Trascinamento dal PC remoto verso questo PC (Windows): dopo che il puntatore è uscito dalla finestra del visore
    /// si aspetta che il tasto venga rilasciato e si guarda cosa c'è sotto. Se è la Scrivania o una cartella aperta in
    /// Esplora file, i file in arrivo vanno spostati proprio lì (come un normale trascinamento), invece di restare in
    /// Scaricati con l'invito a incollarli.
    /// </summary>
    public static class DropPlace
    {
        [StructLayout(LayoutKind.Sequential)] private struct Pt { public int X, Y; }
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out Pt p);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Pt p);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromPoint(Pt pt, [MarshalAs(UnmanagedType.IDispatch)] out object acc, out object child);

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider { [PreserveSig] int QueryService(ref Guid sid, ref Guid iid, out IntPtr ppv); }
        [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOleWindow { [PreserveSig] int GetWindow(out IntPtr hwnd); }

        private static string Class(IntPtr h)
        {
            var sb = new StringBuilder(256);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }

        /// <summary>
        /// Aspetta il rilascio del tasto (al massimo 2 minuti) e dice in quale cartella è stato lasciato il trascinamento.
        /// null = non su una cartella (un altro programma, di nuovo il visore, tasto mai rilasciato).
        /// </summary>
        public static Task<string?> WatchAsync()
        {
            if (!OperatingSystem.IsWindows()) return Task.FromResult<string?>(null);
            var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var th = new Thread(() =>
            {
                string? r = null;
                try { r = Watch(); }
                catch (Exception ex) { SessionLog.Write("TRASCINAMENTO punto di arrivo non riconosciuto: " + ex.Message); }
                tcs.TrySetResult(r);
            }) { IsBackground = true, Name = "DropPlace" };
            th.SetApartmentState(ApartmentState.STA);   // Shell.Application vuole un thread STA
            th.Start();
            return tcs.Task;
        }

        private static string? Watch()
        {
            int vk = GetSystemMetrics(23 /* SM_SWAPBUTTON */) != 0 ? 0x02 : 0x01;
            var sw = Stopwatch.StartNew();
            Pt pt = default;
            while (true)
            {
                if (sw.ElapsedMilliseconds > 120_000) return null;
                GetCursorPos(out pt);
                if ((GetAsyncKeyState(vk) & 0x8000) == 0) break;
                Thread.Sleep(25);
            }
            return FolderAt(pt, true);
        }

        /// <summary>
        /// (miglioria di Claude) Cartella sotto il puntatore, adesso: serve al PC comandato quando chi comanda lascia
        /// dei file sulla sua immagine. null = non c'è una cartella (un altro programma: lì si incolla con Ctrl+V).
        /// </summary>
        public static Task<string?> FolderUnderCursorAsync()
        {
            if (!OperatingSystem.IsWindows()) return Task.FromResult<string?>(null);
            var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var th = new Thread(() =>
            {
                string? r = null;
                try { GetCursorPos(out Pt pt); r = FolderAt(pt, false); }
                catch (Exception ex) { SessionLog.Write("TRASCINAMENTO cartella sotto il puntatore non riconosciuta: " + ex.Message); }
                tcs.TrySetResult(r);
            }) { IsBackground = true, Name = "DropPlace" };
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
            return tcs.Task;
        }

        private static string? FolderAt(Pt pt, bool skipSelf)
        {
            IntPtr hit = WindowFromPoint(pt);
            if (hit == IntPtr.Zero) return null;
            IntPtr root = GetAncestor(hit, 2 /* GA_ROOT */);
            GetWindowThreadProcessId(root, out uint pid);
            if (skipSelf && pid == (uint)Environment.ProcessId) return null;          // lasciato di nuovo sul visore
            string rc = Class(root);
            if (rc == "Progman" || rc == "WorkerW")
            {
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!Directory.Exists(desk)) return null;
                // (miglioria di Claude) lasciato sopra l'icona di una cartella: dentro quella cartella
                string? sub = FolderItemAt(pt, desk, Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
                SessionLog.Write(sub != null ? $"TRASCINAMENTO lasciato sulla cartella {sub} della Scrivania" : $"TRASCINAMENTO lasciato sulla Scrivania ({pt.X},{pt.Y})");
                return sub ?? desk;
            }
            if (rc != "CabinetWClass" && rc != "ExploreWClass")
            {
                SessionLog.Write($"TRASCINAMENTO lasciato su un'altra finestra ({rc}): i file restano in Scaricati e negli appunti");
                return null;
            }
            // la scheda di Esplora file sotto il puntatore (Windows 11 ha più schede nella stessa finestra)
            IntPtr tab = IntPtr.Zero;
            for (IntPtr h = hit; h != IntPtr.Zero && h != root; h = GetParent(h))
                if (Class(h) == "ShellTabWindowClass") { tab = h; break; }
            string? path = ExplorerFolder(root, tab);
            // (miglioria di Claude) lasciato sopra una cartella dell'elenco: dentro quella cartella
            string? inner = path != null ? FolderItemAt(pt, path) : null;
            if (inner != null) { SessionLog.Write($"TRASCINAMENTO lasciato sulla cartella {inner}"); return inner; }
            SessionLog.Write(path != null ? $"TRASCINAMENTO lasciato nella cartella {path}"
                : "TRASCINAMENTO lasciato in Esplora file, ma la cartella non è una cartella del disco: i file restano in Scaricati e negli appunti");
            return path;
        }

        /// <summary>
        /// (miglioria di Claude) L'elemento dell'elenco sotto il puntatore (Esplora file o Scrivania), letto con
        /// l'accessibilità di Windows: se è una cartella dentro <paramref name="bases"/> ne dà il percorso.
        /// Si risale al massimo di tre livelli (in «Dettagli» il punto può cadere su una colonna della riga).
        /// </summary>
        private static string? FolderItemAt(Pt pt, params string[] bases)
        {
            try
            {
                if (AccessibleObjectFromPoint(pt, out object acc, out object child) != 0 || acc == null) return null;
                object cur = acc, id = child ?? 0;
                for (int level = 0; level < 4; level++)
                {
                    int role = 0;
                    try { role = Convert.ToInt32(cur.GetType().InvokeMember("accRole", BindingFlags.GetProperty, null, cur, new[] { id })); } catch { }
                    if (role == 34 /* ROLE_SYSTEM_LISTITEM */)
                    {
                        string? name = null;
                        try { name = cur.GetType().InvokeMember("accName", BindingFlags.GetProperty, null, cur, new[] { id }) as string; } catch { }
                        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                        foreach (string b in bases)
                        {
                            if (string.IsNullOrEmpty(b)) continue;
                            string p = Path.Combine(b, name);
                            if (Directory.Exists(p)) return p;
                        }
                        return null;   // un file o una voce speciale: vale la cartella che lo contiene
                    }
                    // un livello sopra: prima l'oggetto stesso (se il punto era un suo figlio semplice), poi il genitore
                    if (id is int i && i != 0) { id = 0; continue; }
                    object? parent = null;
                    try { parent = cur.GetType().InvokeMember("accParent", BindingFlags.GetProperty, null, cur, null); } catch { }
                    if (parent == null) return null;
                    cur = parent; id = 0;
                }
            }
            catch { }
            return null;
        }

        /// <summary>(miglioria di Claude) Copia gli elementi ricevuti in una cartella, senza sovrascrivere.</summary>
        public static List<string> CopyInto(IEnumerable<string> items, string folder)
        {
            var done = new List<string>();
            foreach (string src in items)
            {
                try
                {
                    string name = Path.GetFileName(src.TrimEnd('\\', '/'));
                    bool dir = Directory.Exists(src);
                    string stem = dir ? name : Path.GetFileNameWithoutExtension(name), ext = dir ? "" : Path.GetExtension(name);
                    string dst = Path.Combine(folder, name);
                    for (int k = 2; File.Exists(dst) || Directory.Exists(dst); k++) dst = Path.Combine(folder, $"{stem} ({k}){ext}");
                    if (dir) CopyDir(src, dst); else File.Copy(src, dst);
                    done.Add(dst);
                }
                catch (Exception ex) { SessionLog.Write($"TRASCINAMENTO {Path.GetFileName(src)} non copiato in {folder}: {ex.Message}"); }
            }
            return done;
        }

        private static object? Get(object o, string name) =>
            o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null);

        private static string? ExplorerFolder(IntPtr root, IntPtr tab)
        {
            var t = Type.GetTypeFromProgID("Shell.Application");
            if (t == null) return null;
            object shell = Activator.CreateInstance(t)!;
            try
            {
                object wins = t.InvokeMember("Windows", BindingFlags.InvokeMethod, null, shell, null)!;
                int count = Convert.ToInt32(Get(wins, "Count"));
                string? first = null;
                for (int i = 0; i < count; i++)
                {
                    object? w = wins.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, wins, new object[] { i });
                    if (w == null) continue;
                    try
                    {
                        if (new IntPtr(Convert.ToInt64(Get(w, "HWND"))) != root) continue;
                        string? p = null;
                        try { p = Get(Get(Get(Get(w, "Document")!, "Folder")!, "Self")!, "Path") as string; } catch { }
                        if (p == null || !Directory.Exists(p)) continue;
                        if (tab == IntPtr.Zero) return p;
                        if (TabOf(w) == tab) return p;
                        first ??= p;
                    }
                    finally { if (Marshal.IsComObject(w)) Marshal.ReleaseComObject(w); }
                }
                return first;
            }
            finally { Marshal.ReleaseComObject(shell); }
        }

        /// <summary>La finestra della scheda (ShellTabWindowClass) di una voce di Shell.Application.Windows().</summary>
        private static IntPtr TabOf(object w)
        {
            try
            {
                var sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");   // SID_STopLevelBrowser
                var iid = new Guid("000214E2-0000-0000-C000-000000000046");   // IID_IShellBrowser
                if (((IServiceProvider)w).QueryService(ref sid, ref iid, out IntPtr sb) != 0 || sb == IntPtr.Zero) return IntPtr.Zero;
                try
                {
                    var ow = (IOleWindow)Marshal.GetObjectForIUnknown(sb);
                    return ow.GetWindow(out IntPtr h) == 0 ? h : IntPtr.Zero;
                }
                finally { Marshal.Release(sb); }
            }
            catch { return IntPtr.Zero; }
        }

        /// <summary>
        /// Sposta gli elementi ricevuti nella cartella dove il trascinamento è stato lasciato (senza sovrascrivere:
        /// «nome (2).ext» se c'è già). Ritorna i nuovi percorsi (quelli non spostati restano dove sono).
        /// </summary>
        public static List<string> MoveInto(IEnumerable<string> items, string folder)
        {
            var moved = new List<string>();
            foreach (string src in items)
            {
                try
                {
                    string name = Path.GetFileName(src.TrimEnd('\\', '/'));
                    bool dir = Directory.Exists(src);
                    string stem = dir ? name : Path.GetFileNameWithoutExtension(name), ext = dir ? "" : Path.GetExtension(name);
                    string dst = Path.Combine(folder, name);
                    for (int k = 2; File.Exists(dst) || Directory.Exists(dst); k++) dst = Path.Combine(folder, $"{stem} ({k}){ext}");
                    if (dir)
                    {
                        if (string.Equals(Path.GetPathRoot(src), Path.GetPathRoot(dst), StringComparison.OrdinalIgnoreCase)) Directory.Move(src, dst);
                        else { CopyDir(src, dst); Directory.Delete(src, true); }
                    }
                    else File.Move(src, dst);
                    moved.Add(dst);
                }
                catch (Exception ex)
                {
                    SessionLog.Write($"TRASCINAMENTO {Path.GetFileName(src)} non spostato in {folder}: {ex.Message}");
                    moved.Add(src);
                }
            }
            return moved;
        }

        private static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }
}

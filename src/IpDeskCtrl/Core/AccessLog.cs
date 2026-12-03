using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// Registro degli accessi a questo PC: chi si è collegato, quando, per quanto, da dove, oppure perché è stato
    /// rifiutato. Una riga per accesso in accessi.csv (cartella condivisa, la scrive il servizio, la legge la finestra).
    /// Si tiene l'ultimo anno (al massimo 5000 righe).
    /// </summary>
    public static class AccessLog
    {
        public static string FilePath => Path.Combine(DataPaths.Shared, "accessi.csv");
        private const string Header = "inizio_utc;fine_utc;numero;nome;sistema;esito;durata_s;via;nota";

        public sealed record Entry(DateTime Start, DateTime End, string Number, string Name, string Os, string Outcome, int Seconds, string Route, string Note);

        public static void Add(Entry e)
        {
            static string C(string s) => (s ?? "").Replace(';', ',').Replace('\n', ' ').Replace('\r', ' ');
            string line = string.Join(';', e.Start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                e.End.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), C(e.Number), C(e.Name), C(e.Os), C(e.Outcome),
                e.Seconds.ToString(CultureInfo.InvariantCulture), C(e.Route), C(e.Note));
            lock (SessionLog.Lock)
            {
                try
                {
                    bool fresh = !File.Exists(FilePath);
                    var lines = fresh ? new List<string> { Header } : new List<string>(File.ReadAllLines(FilePath, Encoding.UTF8));
                    lines.Add(line);
                    if (lines.Count > 5001) lines.RemoveRange(1, lines.Count - 5001);
                    File.WriteAllLines(FilePath, lines, new UTF8Encoding(false));
                    if (fresh && !OperatingSystem.IsWindows()) try { Compat.SetUnixMode(FilePath, 0b110_110_110); } catch { }
                }
                catch { }
            }
        }

        /// <summary>Gli accessi, dal più recente.</summary>
        public static List<Entry> Read()
        {
            var list = new List<Entry>();
            try
            {
                if (!File.Exists(FilePath)) return list;
                string[] lines;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                    lines = sr.ReadToEnd().Split('\n');
                var limit = DateTime.UtcNow.AddYears(-1);
                for (int i = 1; i < lines.Length; i++)
                {
                    var f = lines[i].TrimEnd('\r').Split(';');
                    if (f.Length < 9) continue;
                    if (!DateTime.TryParseExact(f[0], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var a)) continue;
                    DateTime.TryParseExact(f[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var b);
                    if (a < limit) continue;
                    int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sec);
                    list.Add(new Entry(a, b, f[2], f[3], f[4], f[5], sec, f[7], f[8]));
                }
            }
            catch { }
            list.Reverse();
            return list;
        }
    }
}

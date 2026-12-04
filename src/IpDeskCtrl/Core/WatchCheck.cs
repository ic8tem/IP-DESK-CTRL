using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Net;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// (miglioria di Claude) Avvisi sul telefono: per i PC della rubrica segnati «avvisami» guarda sui broker se si sono
    /// spenti o riaccesi e se hanno rifiutato una richiesta di collegamento. Su Android lo fa un lavoro periodico (ogni ora).
    /// </summary>
    public static class WatchCheck
    {
        public sealed record Alert(string Number, int Kind, string Title, string Text);

        /// <summary>Impostazioni già aperte dall'app (stesso processo): si usano quelle, per non sovrascriverle.</summary>
        public static AppSettings? Live { get; set; }

        /// <summary>Un PC è «acceso» se ha rinnovato l'annuncio da meno di così.</summary>
        private static readonly TimeSpan OnlineAge = TimeSpan.FromMinutes(8);

        public static void Armed(HistoryEntry h)
        {
            h.WatchState = 0;
            h.WatchRefused = DateTime.UtcNow.Ticks;   // le richieste rifiutate prima non contano
        }

        public static async Task<List<Alert>> RunAsync(CancellationToken ct)
        {
            var s = Live ?? AppSettings.Load();
            var alerts = new List<Alert>();
            var list = s.History.Where(h => h.Watch).ToList();
            if (list.Count == 0) return alerts;
            var p = await ViewerRendezvous.PresenceAsync(list.Select(h => h.Number).ToList(), s.MqttBrokers, ct);
            // nessuna risposta per nessuno: broker non raggiunti (telefono senza rete), non vuol dire «spenti»
            if (p.Values.All(v => v == null)) { SessionLog.Write("AVVISI controllo saltato: broker non raggiunti"); return alerts; }
            foreach (var h in list)
            {
                string name = h.Alias.Length > 0 ? h.Alias : Identity.Format(h.Number);
                p.TryGetValue(h.Number, out var age);
                int st = age != null && age.Value < OnlineAge ? 1 : 2;
                if (h.WatchState != 0 && st != h.WatchState)
                    alerts.Add(st == 1
                        ? new Alert(h.Number, 0, L.F("{0} è di nuovo acceso", name), L.F("{0} è tornato in linea.", Identity.Format(h.Number)))
                        : new Alert(h.Number, 0, L.F("{0} sembra spento", name), age == null
                            ? L.F("{0} non è più in linea.", Identity.Format(h.Number))
                            : L.F("{0} non si fa sentire da {1} minuti.", Identity.Format(h.Number), (int)age.Value.TotalMinutes)));
                h.WatchState = st;
                if (ViewerRendezvous.Refusals.TryGetValue(h.Number, out var r) && r.Ticks > h.WatchRefused)
                {
                    var when = new DateTime(r.Ticks, DateTimeKind.Utc).ToLocalTime();
                    alerts.Add(new Alert(h.Number, 1, L.F("{0}: richiesta di collegamento rifiutata", name),
                        L.F("Alle {0} {1} ha rifiutato una richiesta di collegamento.", when.ToString("HH:mm dd/MM"), Identity.Format(h.Number))));
                    h.WatchRefused = r.Ticks;
                }
            }
            s.Save();
            foreach (var a in alerts) SessionLog.Write("AVVISO " + a.Title);
            return alerts;
        }
    }
}

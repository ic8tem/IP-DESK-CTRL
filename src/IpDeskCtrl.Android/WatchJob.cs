using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.App.Job;
using Android.Content;
using Android.OS;
using IpDeskCtrl.Core;

namespace IpDeskCtrl.Android
{
    /// <summary>
    /// (miglioria di Claude) Avvisi sul telefono: ogni ora (quando c'è rete) controlla i PC «avvisami» della rubrica
    /// e manda una notifica se uno si è spento, si è riacceso o ha rifiutato una richiesta di collegamento.
    /// </summary>
    [Service(Exported = true, Permission = "android.permission.BIND_JOB_SERVICE")]
    public class WatchJob : JobService
    {
        private const int JobId = 4207;
        private const string Channel = "ipdesk-avvisi";
        private CancellationTokenSource? _cts;

        public static void Schedule(Context ctx, bool on)
        {
            try
            {
                var js = (JobScheduler?)ctx.GetSystemService(JobSchedulerService);
                if (js == null) return;
                if (!on) { js.Cancel(JobId); return; }
                if (js.GetPendingJob(JobId) != null) return;
                var info = new JobInfo.Builder(JobId, new ComponentName(ctx, Java.Lang.Class.FromType(typeof(WatchJob))))
                    .SetRequiredNetworkType(NetworkType.Any)
                    .SetPeriodic(60 * 60 * 1000L)
                    .SetPersisted(true)
                    .Build();
                int r = js.Schedule(info);
                ErrorLog.Write("Avvisi sul telefono: controllo orario " + (r == JobScheduler.ResultSuccess ? "attivo" : "non accettato"));
            }
            catch (Exception ex) { ErrorLog.Write("Avvisi sul telefono: " + ex.Message); }
        }

        public override bool OnStartJob(JobParameters? p)
        {
            _cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var ct = _cts.Token;
            _ = Task.Run(async () =>
            {
                try
                {
                    // app chiusa: il processo parte solo per questo lavoro e la cartella dati va impostata qui
                    Platform.DataFolder ??= Path.Combine(FilesDir!.AbsolutePath, "IP-DESK-CTRL");
                    var alerts = await WatchCheck.RunAsync(ct);
                    foreach (var a in alerts) Notify(a);
                }
                catch (Exception ex) { ErrorLog.Write("Avvisi sul telefono: " + ex.Message); }
                finally { try { JobFinished(p, false); } catch { } }
            });
            return true;
        }

        public override bool OnStopJob(JobParameters? p)
        {
            try { _cts?.Cancel(); } catch { }
            return true;
        }

        private void Notify(WatchCheck.Alert a)
        {
            var nm = (NotificationManager?)GetSystemService(NotificationService);
            if (nm == null) return;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
                nm.CreateNotificationChannel(new NotificationChannel(Channel, L.T("Avvisi sui PC della rubrica"), NotificationImportance.Default));
            var open = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable);
            var b = Build.VERSION.SdkInt >= BuildVersionCodes.O ? new Notification.Builder(this, Channel) : new Notification.Builder(this);
            var n = b.SetContentTitle(a.Title)
                .SetContentText(a.Text)
                .SetSmallIcon(Resource.Drawable.icon)
                .SetAutoCancel(true)
                .SetContentIntent(open)
                .Build();
            // un avviso per PC e per tipo: quello nuovo sostituisce il vecchio
            nm.Notify(1000 + (int)(long.Parse(a.Number) % 100000) * 2 + a.Kind, n);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Database;
using Android.OS;
using Android.Provider;
using IpDeskCtrl.Core;
using SkiaSharp;

namespace IpDeskCtrl.Android
{
    /// <summary>
    /// (miglioria di Claude) Appunti di Android con le immagini: testo e file passano da quelli di Avalonia, le immagini
    /// dal ClipboardManager del sistema (in arrivo: un PNG nella cache dell'app, dato agli altri tramite
    /// <see cref="ClipImageProvider"/>; in partenza: l'immagine copiata in un'altra app, convertita in PNG).
    /// </summary>
    public sealed class AndroidClipboard : IClipboardBridge
    {
        private readonly IClipboardBridge _inner;
        private readonly Context _ctx;
        private ClipboardManager? _cm;
        private int _seq = 1;

        public AndroidClipboard(IClipboardBridge inner, Context ctx)
        {
            _inner = inner;
            _ctx = ctx;
            try
            {
                _cm = (ClipboardManager?)ctx.GetSystemService(Context.ClipboardService);
                if (_cm != null) _cm.PrimaryClipChanged += (_, _) => Interlocked.Increment(ref _seq);
            }
            catch (Exception ex) { ErrorLog.Write("Appunti di Android: " + ex.Message); }
        }

        public Task<string?> GetTextAsync() => _inner.GetTextAsync();
        public Task SetTextAsync(string text) => _inner.SetTextAsync(text);
        public Task<List<string>> GetFilesAsync() => _inner.GetFilesAsync();
        public Task<bool> SetFilesAsync(List<string> paths) => _inner.SetFilesAsync(paths);
        public Task<bool> SetFilesAsync(List<string> paths, bool move) => _inner.SetFilesAsync(paths, move);

        public Task<uint> SequenceAsync() => Task.FromResult(_cm == null ? 0u : (uint)Volatile.Read(ref _seq));

        public Task<byte[]?> GetImageAsync() => OnUi(() =>
        {
            try
            {
                var clip = _cm?.PrimaryClip;
                var desc = clip?.Description;
                if (clip == null || desc == null || clip.ItemCount == 0 || !desc.HasMimeType("image/*")) return null;
                var uri = clip.GetItemAt(0)?.Uri;
                if (uri == null) return null;
                using var input = _ctx.ContentResolver?.OpenInputStream(uri);
                if (input == null) return null;
                using var ms = new MemoryStream();
                input.CopyTo(ms);
                byte[] raw = ms.ToArray();
                if (raw.Length > 8 && raw[0] == 0x89 && raw[1] == 0x50) return raw;   // già PNG
                using var bmp = SKBitmap.Decode(raw);
                if (bmp == null) return null;
                using var img = SKImage.FromBitmap(bmp);
                using var data = img.Encode(SKEncodedImageFormat.Png, 100);
                return data?.ToArray();
            }
            catch (Exception ex) { ErrorLog.Write("Immagine dagli appunti di Android: " + ex.Message); return null; }
        });

        public Task<bool> SetImageAsync(byte[] png) => OnUi(() =>
        {
            try
            {
                if (_cm == null) return false;
                string dir = Path.Combine(_ctx.CacheDir!.AbsolutePath, "appunti");
                Directory.CreateDirectory(dir);
                // nome nuovo a ogni immagine: le app che hanno già letto la vecchia non si confondono
                foreach (var old in Directory.GetFiles(dir)) { try { File.Delete(old); } catch { } }
                string name = $"immagine-{DateTime.Now:HHmmss}.png";
                File.WriteAllBytes(Path.Combine(dir, name), png);
                var uri = global::Android.Net.Uri.Parse($"content://{ClipImageProvider.Authority}/{name}");
                var clip = ClipData.NewUri(_ctx.ContentResolver, "immagine", uri);
                _cm.PrimaryClip = clip;
                return true;
            }
            catch (Exception ex) { ErrorLog.Write("Immagine negli appunti di Android: " + ex.Message); return false; }
        });

        private static Task<T> OnUi<T>(Func<T> f)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var act = MainActivity.Current;
            void Run() { try { tcs.TrySetResult(f()); } catch (Exception ex) { tcs.TrySetException(ex); } }
            if (act == null || Looper.MyLooper() == Looper.MainLooper) Run();
            else act.RunOnUiThread(Run);
            return tcs.Task;
        }
    }

    /// <summary>(miglioria di Claude) Dà alle altre app, in sola lettura, l'immagine messa negli appunti da IP-DESK-CTRL.</summary>
    [ContentProvider(new[] { Authority }, Exported = false, GrantUriPermissions = true)]
    public sealed class ClipImageProvider : ContentProvider
    {
        public const string Authority = "it.ic8tem.ipdeskctrl.appunti";

        public override bool OnCreate() => true;

        private string? FileOf(global::Android.Net.Uri? uri)
        {
            string? name = uri?.LastPathSegment;
            if (string.IsNullOrEmpty(name) || name.Contains('/') || name.Contains("..") || Context?.CacheDir == null) return null;
            string p = Path.Combine(Context.CacheDir.AbsolutePath, "appunti", name);
            return File.Exists(p) ? p : null;
        }

        public override string? GetType(global::Android.Net.Uri uri) => "image/png";

        public override ParcelFileDescriptor? OpenFile(global::Android.Net.Uri uri, string mode)
        {
            string? p = FileOf(uri);
            if (p == null) throw new Java.IO.FileNotFoundException(uri.ToString());
            return ParcelFileDescriptor.Open(new Java.IO.File(p), ParcelFileMode.ReadOnly);
        }

        public override ICursor? Query(global::Android.Net.Uri uri, string[]? projection, string? selection, string[]? selectionArgs, string? sortOrder)
        {
            string? p = FileOf(uri);
            if (p == null) return null;
            var c = new MatrixCursor(new[] { IOpenableColumns.DisplayName, IOpenableColumns.Size });
            c.AddRow(new Java.Lang.Object[] { new Java.Lang.String(Path.GetFileName(p)), new Java.Lang.Long(new FileInfo(p).Length) });
            return c;
        }

        public override global::Android.Net.Uri? Insert(global::Android.Net.Uri uri, ContentValues? values) => null;
        public override int Delete(global::Android.Net.Uri uri, string? selection, string[]? selectionArgs) => 0;
        public override int Update(global::Android.Net.Uri uri, ContentValues? values, string? selection, string[]? selectionArgs) => 0;
    }
}

using System.Collections.Generic;
using System.Threading.Tasks;

namespace IpDeskCtrl.Core
{
    /// <summary>Appunti del sistema, letti e scritti dall'interfaccia (thread dell'interfaccia).</summary>
    public interface IClipboardBridge
    {
        Task<string?> GetTextAsync();
        Task SetTextAsync(string text);
        /// <summary>File e cartelle negli appunti (percorsi locali); vuoto se non ce ne sono.</summary>
        Task<List<string>> GetFilesAsync();
        /// <summary>Mette file e cartelle negli appunti; false se il sistema non lo permette.</summary>
        Task<bool> SetFilesAsync(List<string> paths);
        /// <summary>Come sopra; move = all'incolla i file si spostano (come dopo Ctrl+X) invece di essere copiati.</summary>
        Task<bool> SetFilesAsync(List<string> paths, bool move) => SetFilesAsync(paths);
        /// <summary>(miglioria di Claude) Contatore che cambia a ogni modifica degli appunti (0 = non disponibile).</summary>
        Task<uint> SequenceAsync() => Task.FromResult(0u);
        /// <summary>Immagine negli appunti come file BMP (null se non c'è un'immagine o se c'è anche del testo).</summary>
        Task<byte[]?> GetImageAsync() => Task.FromResult<byte[]?>(null);
        /// <summary>Mette negli appunti un'immagine (file BMP).</summary>
        Task<bool> SetImageAsync(byte[] bmp) => Task.FromResult(false);
    }
}

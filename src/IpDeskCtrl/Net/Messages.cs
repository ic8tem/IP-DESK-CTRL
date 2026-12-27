using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IpDeskCtrl.Net
{
    /// <summary>Tipi di messaggio (primo byte del testo in chiaro di ogni frame cifrato).</summary>
    public static class Msg
    {
        // ---- sessione
        public const byte Hello = 0x01;          // str versione | str sistema operativo | str nome del PC | bool IP-TRX-CTRL installato | str funzioni (0.5+, vedi AppVersion.Caps)
        public const byte Accept = 0x02;         // u8 stato (AcceptState) | str motivo
        public const byte Bye = 0x03;            // str motivo
        public const byte Ping = 0x04;           // i64 ticks
        public const byte Pong = 0x05;           // i64 ticks
        public const byte AuthChallenge = 0x06;  // host -> visore: i32 n | sale | i32 iterazioni | i32 n | nonce | str avviso
        public const byte AuthResponse = 0x07;   // visore -> host: i32 n | chiave PBKDF2 nel canale cifrato (0 byte = annulla: decide chi è al PC)

        // ---- schermo (host -> visore, salvo dove indicato)
        public const byte Monitors = 0x10;       // i32 n | n × (str nome | i32 x y w h | bool principale) | i32 scelto (-1 = tutti)
        public const byte SelectMonitor = 0x11;  // visore -> host: i32 indice (-1 = tutti)
        public const byte SetQuality = 0x12;     // visore -> host: str qualità
        public const byte SetAudio = 0x13;       // visore -> host: bool
        public const byte Refresh = 0x14;        // visore -> host: rimanda tutta l'immagine
        public const byte SetMic = 0x15;         // visore -> host: bool (0.5+: il visore manda il suo microfono)
        public const byte Resize = 0x16;         // visore -> host: i32 larghezza | i32 altezza in pixel (0, 0 = risoluzione originale) (0.5+)
        public const byte FrameStart = 0x20;     // i32 id | i32 larghezza | i32 altezza | bool completo
        public const byte Tile = 0x21;           // i32 id | i32 x y w h | u8 formato | i32 n | n byte
        public const byte FrameEnd = 0x22;       // i32 id | i32 ms di cattura+codifica
        public const byte FrameAck = 0x23;       // visore -> host: i32 id
        public const byte Cursor = 0x24;         // i32 x | i32 y | bool visibile (coordinate dell'immagine)
        public const byte ScreenNote = 0x25;     // str avviso dell'host (permessi mancanti, Wayland…)
        // video compresso (0.5+, al posto dei riquadri quando entrambi hanno ffmpeg)
        public const byte VideoStart = 0x26;     // i32 generazione | str codec (h264, hevc, av1) | i32 larghezza | i32 altezza | str codificatore
        public const byte VideoData = 0x27;      // i32 generazione | flusso grezzo del codec
        public const byte VideoAck = 0x28;       // visore -> host: i32 generazione | i32 fotogrammi decodificati
        public const byte SetCodec = 0x17;       // visore -> host: str auto | h264 | hevc | av1 | jpeg

        // ---- ingresso (visore -> host)
        public const byte MouseMove = 0x30;      // i32 x | i32 y
        public const byte MouseButton = 0x31;    // u8 tasto | bool giù | i32 x | i32 y
        public const byte Wheel = 0x32;          // i32 dx | i32 dy (120 = uno scatto)
        public const byte Key = 0x33;            // u16 codice evdev | bool giù
        public const byte ReleaseAll = 0x34;     // rilascia tasti e pulsanti rimasti premuti
        public const byte Combo = 0x35;          // str combinazione speciale (es. «ctrl-alt-del»)

        // ---- audio e UDP
        public const byte Audio = 0x40;          // u32 seq | ADPCM (quando UDP non passa); dal visore all'host è il microfono (0.5+)
        public const byte UdpOffer = 0x50;       // str candidati "ip:porta;…" | i32 passo NAT simmetrico
        public const byte UdpOn = 0x51;          // u8 1 = ricevo su UDP

        // ---- testo digitato (tastiera del telefono): caratteri Unicode, non tasti
        public const byte Text = 0x36;           // str testo

        // ---- appunti e file (nei due versi)
        public const byte Clipboard = 0x60;      // str testo degli appunti
        public const byte FileOffer = 0x61;      // i32 id | u8 scopo | i32 n | n × (str percorso relativo | i64 byte)
        public const byte FileChunk = 0x62;      // i32 id | i32 indice | i32 n | n byte
        public const byte FileDone = 0x63;       // i32 id
        public const byte FileFetch = 0x64;      // chiede all'altro PC i file che ha negli appunti
        public const byte FilesAvailable = 0x65; // i32 numero | i64 byte | str primo nome (file negli appunti dell'altro PC)
        public const byte FileCancel = 0x66;     // i32 id | str motivo

        // ---- comandi del PC (visore -> host)
        public const byte Reboot = 0x70;         // riavvia il PC remoto (serve il permesso di comandarlo)
        public const byte StartTrx = 0x71;       // avvia IP-TRX-CTRL sul PC remoto
        public const byte Resume = 0x73;         // u8 0 = l'host si aggiorna, 1 = il visore si aggiorna, 2 = Windows si spegne o si riavvia sull'host (0.7.5+) | i32 secondi: il collegamento riprende da solo (0.5.1+)
        public const byte Visible = 0x18;        // visore -> host: bool finestra visibile (ridotta a icona o nascosta = pausa) (0.5.1+)
        public const byte Volume = 0x72;         // u8 0 = giù, 1 = su, 2 = muto sì/no (0.5+)

        // ---- tunnel di porte: una porta di qui porta a un indirizzo raggiungibile dal PC remoto (0.5+)
        public const byte TunnelOpen = 0x90;     // visore -> host: i32 id | str indirizzo | i32 porta
        public const byte TunnelOk = 0x91;       // host -> visore: i32 id | bool aperto | str motivo
        public const byte TunnelData = 0x92;     // nei due versi: i32 id | dati
        public const byte TunnelClose = 0x93;    // nei due versi: i32 id

        // ---- cartella condivisa: una cartella del visore come disco del PC remoto (0.5+)
        public const byte DriveOpen = 0x80;      // visore -> host: str nome della cartella | bool sola lettura
        public const byte DriveClose = 0x81;     // nei due versi: str motivo
        public const byte DriveReq = 0x82;       // host -> visore: i32 id | u8 operazione | str percorso | str secondo percorso | i64 posizione | i32 n | n byte
        public const byte DriveResp = 0x83;      // visore -> host: i32 id | i32 stato (0 = ok, altrimenti codice HTTP) | i32 n | n byte
        public const byte DriveState = 0x84;     // host -> visore: bool montato | str dove (lettera, percorso) o motivo

        // ---- gestione file a due pannelli: il visore sfoglia e trasferisce i file del PC remoto (0.5.22+)
        public const byte FsReq = 0x86;          // visore -> host: come DriveReq, percorsi assoluti («» = radice)
        public const byte FsResp = 0x87;         // host -> visore: come DriveResp

        // ---- chat tra chi comanda e chi è davanti al PC (0.5.22+)
        public const byte Chat = 0x88;           // nei due versi: str testo
        // ---- accesso completo di Windows (0.5.23+)
        public const byte HostAccess = 0x8B;     // host -> visore: u8 servizio (0 n/d, 1 attivo, 2 installabile, 3 non installabile), u8 UAC in corso, u8 «avvia come amministratore» permesso
        public const byte InstallService = 0x8C; // visore -> host: installa il servizio (chi è al PC risponde sì alla UAC)
        public const byte RunAdmin = 0x8D;       // visore -> host: str programma (cmd, powershell, taskmgr, regedit, services, compmgmt, devmgmt)
        public const byte DragOut = 0x8E;        // visore -> host: il puntatore è uscito dalla finestra col tasto premuto (trascinamento verso chi comanda)
        public const byte Recording = 0x8A;      // visore -> host: u8 1 = sta registrando la sessione, 0 = ha smesso
        public const byte ClipImage = 0xA0;      // nei due versi: u8 0 = PNG, byte[] immagine negli appunti (miglioria di Claude)
        public const byte FileOffer2 = 0xA2;     // come FileOffer, ripresa dopo una caduta: i32 id | str chiave | u8 ripresa | u8 scopo | i32 n | n × (str | i64) (miglioria di Claude)
        public const byte FileResumeAt = 0xA3;   // chi riceve -> chi invia: i32 id | i32 file da cui ripartire | i64 byte già arrivati di quel file (miglioria di Claude)
        public const byte PrintHere = 0xA4;      // visore -> host: u8 1 = mandami le stampe (stampante «IP-DESK-CTRL»), 0 = basta (miglioria di Claude)
        public const byte WindowList = 0xA5;       // visore -> host: (vuoto) chiede le finestre; host -> visore: i32 n | n × (i64 | str titolo | str programma) (miglioria di Claude)
        public const byte WindowToVirtual = 0xA6;  // visore -> host: i64 finestra da spostare su un nuovo monitor virtuale (miglioria di Claude)
        public const byte OpenMonitor = 0xA7;      // host -> visore: i32 monitor da aprire in una nuova finestra (miglioria di Claude)
        public const byte InputReset = 0xA8;     // visore -> host: u8 passo (1 = il puntatore non si muove: ricrea mouse e tastiera; 2 = idem e spiega) (miglioria di Claude)
        public const byte InputStatus = 0xA9;    // host -> visore: u8 passo | str motivo ("" = mouse e tastiera a posto) (miglioria di Claude)
        public const byte ClipShare = 0xAB;      // visore -> host: u8 1 = appunti condivisi, 0 = non passano più da soli (miglioria di Claude)
        public const byte OthersConnected = 0xAA; // host -> visore: i32 n | n × (str numero | str nome del PC): gli altri collegati insieme (miglioria di Claude)
        public const byte VirtualDisplays = 0xA1; // host -> visore: i32 monitor virtuali (-1 = driver assente); visore -> host: i32 quanti ne vuole (miglioria di Claude)
        public const byte ViewSize = 0x8F;       // visore -> host: i32 w, i32 h spazio della finestra in pixel veri (0 = immagine intera, zoom)
        public const byte Draw = 0x89;           // visore -> host: u8 op (0 continua, 1 nuovo tratto, 2 cancella), u16 n, n × (u16 x, u16 y) in 0..65535
    }

    public enum AcceptState : byte { Waiting = 0, Accepted = 1, Rejected = 2, Busy = 3, Disabled = 4 }

    public sealed class MsgWriter
    {
        private readonly MemoryStream _ms = new();
        private readonly BinaryWriter _w;
        public MsgWriter(byte type) { _w = new BinaryWriter(_ms, Encoding.UTF8); _w.Write(type); }
        public MsgWriter I32(int v) { _w.Write(v); return this; }
        public MsgWriter U32(uint v) { _w.Write(v); return this; }
        public MsgWriter I64(long v) { _w.Write(v); return this; }
        public MsgWriter F32(float v) { _w.Write(v); return this; }
        public MsgWriter U8(byte v) { _w.Write(v); return this; }
        public MsgWriter U16(ushort v) { _w.Write(v); return this; }
        public MsgWriter Bool(bool v) { _w.Write((byte)(v ? 1 : 0)); return this; }
        public MsgWriter Str(string? v) { _w.Write(v ?? ""); return this; }
        public MsgWriter Bytes(byte[] v) { _w.Write(v); return this; }
        public MsgWriter Bytes(byte[] v, int offset, int count) { _w.Write(v, offset, count); return this; }
        public byte[] Build() { _w.Flush(); return _ms.ToArray(); }
    }

    public sealed class MsgReader
    {
        private readonly BinaryReader _r;
        public byte Type { get; }
        public MsgReader(byte[] data)
        {
            _r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            Type = _r.ReadByte();
        }
        public bool AtEnd => _r.BaseStream.Position >= _r.BaseStream.Length;
        public int I32() => _r.ReadInt32();
        public uint U32() => _r.ReadUInt32();
        public long I64() => _r.ReadInt64();
        public float F32() => _r.ReadSingle();
        public byte U8() => _r.ReadByte();
        public ushort U16() => _r.ReadUInt16();
        public bool Bool() => _r.ReadByte() == 1;
        public string Str() => _r.ReadString();
        public byte[] Bytes(int count) => _r.ReadBytes(count);
        public byte[] Rest() => _r.ReadBytes((int)(_r.BaseStream.Length - _r.BaseStream.Position));
    }
}

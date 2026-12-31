# Problemi e registri

## Messaggi frequenti

| Cosa vedi | Causa e rimedio |
|---|---|
| Schermo **nero** e «Windows ha bloccato mouse e tastiera» | Il PC remoto è bloccato, su una finestra UAC o su un programma da amministratore. Installa sul PC remoto il [servizio di Windows](Servizio-di-Windows) (opzione **Accesso completo**). |
| «Nessuno al PC per accettare» | Il PC è acceso ma nessuno ha fatto l'accesso. Entrano solo i numeri con [accesso senza conferma](Accesso-senza-conferma). |
| Schermo **nero** e avviso «sessione … scollegata … (Desktop remoto di Windows, RDP)» | Sul PC remoto è rimasta una sessione di Desktop remoto scollegata, che spegne lo schermo vero. Con il servizio torna sullo schermo da sola: vedi [Servizio di Windows](Servizio-di-Windows#sessione-lasciata-scollegata-da-desktop-remoto-rdp). |
| «Il PC remoto non risponde (…): forse è spento, bloccato o senza internet» | Il PC remoto non si fa sentire sui server MQTT da oltre 7 minuti. Il visore aspetta da solo che torni (fino a 24 ore) e si ricollega; **Riprova ora** prova subito. Vedi [Primo collegamento](Primo-collegamento#se-il-collegamento-cade). |
| «Il PC remoto si spegne o si riavvia» | Windows si sta spegnendo o riavviando di là: la finestra aspetta e rientra da sola appena il PC torna. |
| Clic su **Collegati** e non succede niente | Prima della 0.7.5 la finestra di quel PC era già aperta, magari ridotta a icona o su un altro monitor: chiudila e ricollegati. Dalla 0.7.5 la finestra torna davanti e si ricollega. |
| Il mouse non comanda il PC remoto | Il programma riprova da solo; se non basta, l'avviso dice il motivo: PC remoto bloccato, finestra UAC (serve il [servizio](Servizio-di-Windows)), solo visione o comandi che non arrivano. Nel registro le righe «INGRESSO». |
| «Collegato passando dai server MQTT (ultima strada): l'immagine arriva lenta» | Nessuna strada diretta tra i due PC. Attiva l'UPnP sul router di almeno uno dei due, oppure collega il telefono al Wi-Fi. Vedi [Rete e porte](Rete-e-porte). |
| Il collegamento si chiude da solo dopo un po' | È il limite dei [collegamenti inattivi](Primo-collegamento#collegamenti-inattivi), che conta solo con la finestra nascosta; si cambia in Impostazioni. |
| **Disconnetti** non chiude e il riquadro «comandato da» resta | Dalla 0.7.6 la sessione si chiude al massimo in 8 s e, con il servizio, il riquadro rimasto senza collegamento sparisce dopo il controllo con il servizio: vedi [Servizio di Windows](Servizio-di-Windows#disconnetti-con-il-servizio). Prima bisognava riavviare il servizio o il PC. |
| «l'altro PC non risponde più da 90 s» | Dall'altro PC non arrivava più niente, nemmeno i controlli ogni 2 s: il collegamento è stato chiuso come caduto (dalla 0.7.6); il visore si ricollega da solo. |
| «Uscita audio non disponibile» / BadDeviceId | Sul tuo PC non c'è un'uscita audio attiva (casse o cuffie scollegate o disattivate). L'audio riparte da solo appena ne colleghi una. |
| ⚠ nello storico: «L'altro dispositivo ha la …» | Versioni diverse ma compatibili: si collegano, ma le funzioni nuove ci sono solo aggiornando il più vecchio. |
| Riducendo a icona la finestra del visore la qualità scendeva | Dalla 0.5.1 il PC remoto va in pausa (un fotogramma al secondo) e la qualità resta quella di prima. |
| Il video resta a riquadri | Serve ffmpeg su tutti e due i PC (vedi [Video compresso](Video)); nel `sessioni.log` la riga VIDEO dice quali codificatori ha trovato. |
| Tunnel: «la porta … è occupata» | Un altro programma usa già quella porta qui: scegli un'altra porta di qui. |
| «L'altro PC usa la versione … (protocollo …): aggiorna tutti e due» | I due dispositivi hanno protocolli diversi: aggiorna entrambi all'ultima versione. |
| Il collegamento non parte mai | Controlla che il PC remoto sia acceso con il programma aperto (o col servizio). Con NAT simmetrico/CGNAT su entrambi i lati può non esserci strada: attiva l'UPnP su almeno un router. |
| Mac: schermo nero o mouse fermo | Concedi **Registrazione schermo** e **Accessibilità** e riavvia il programma. |
| Linux Wayland: niente immagine | Usa la sessione **Xorg** (GNOME e KDE su Wayland non permettono la cattura). |
| Ho chiuso la finestra ma il PC è ancora raggiungibile | È voluto: la X nasconde soltanto. Per uscire: clic destro sull'icona vicino all'orologio › **Esci da IP-DESK-CTRL**. |
| La mia voce si sente dalle casse del PC remoto ma i programmi non la sentono | Serve un cavo audio virtuale sul PC remoto (VB-CABLE su Windows, BlackHole su Mac): vedi [Plancia di comando](Plancia-di-comando#microfono). |
| «Windows non ha montato la cartella» | Avvia il servizio **WebClient** (services.msc › Client WebDAV › Avvia, tipo di avvio Manuale o Automatico) sul PC remoto. |
| Risoluzione adatta: «Sul Mac la risoluzione non si adatta ancora» | Per ora funziona su Windows e Linux X11. |
| Mouse collegato al telefono: il tasto destro chiudeva il collegamento | Dalla 0.5 il tasto destro fa clic destro. |
| Linux: dopo la X non vedo l'icona | Il desktop non ha l'area di notifica (per esempio GNOME senza l'estensione «AppIndicator»). Riavvia IP-DESK-CTRL dal menu: si riapre la finestra; per uscire usa Impostazioni › **Esci dal programma**. |
| Android: tocchi che non arrivano | Attiva **Impostazioni › Accessibilità › IP-DESK-CTRL**. |

## Registri

Nella cartella dei dati (Impostazioni › **Apri cartella dati**):

- `sessioni.log` — un solo registro: collegamenti, porte, broker, UDP, monitor, audio ed errori (righe «ERRORE»). Tiene gli ultimi 30 giorni (dalla 0.7.0). Fino alla 0.5.14 gli errori stavano a parte in `errori.log`: dalla 0.5.15 sono fusi qui, in ordine di tempo.

| Sistema | Cartella |
|---|---|
| Windows (installato) | `C:\Program Files\IP-DESK-CTRL\dati` (anche il servizio scrive lì) |
| Windows portatile | `dati` accanto al programma |
| Linux, Raspberry Pi (.deb, .rpm, Arch, Slackware) | `/opt/ip-desk-ctrl/dati` |
| AppImage, Linux portatile | `dati` accanto al programma |
| Snap, Flatpak, macOS | `~/.config/IP-DESK-CTRL` |

Dentro `dati`: `sessioni.log` e `storico.json` comuni; `utenti/<nome>` con impostazioni e chiave di ogni utente (leggibile solo da lui); `servizio` con la chiave del servizio di Windows (solo sistema e amministratori). Fino alla 0.5.14 i dati stavano in AppData / ProgramData / `~/.config`: al primo avvio della 0.5.15 si spostano da soli.

Sul telefono: Impostazioni › **Informazioni e licenze** › **Condividi il registro** (dalla 0.5.2).

Per sapere chi è entrato in questo PC, e chi è stato rifiutato, c'è anche il pulsante **Accessi a questo PC** nella finestra principale.

### Righe utili nel registro

| Riga | Cosa vuol dire |
|---|---|
| «SESSIONE … non risponde: aspetto che torni in linea» | Il visore è passato all'attesa del PC spento o senza internet |
| «SERVIZIO la sessione … era scollegata (Desktop remoto di Windows)…» | Il servizio ha riportato sullo schermo una sessione RDP rimasta scollegata |
| «SERVIZIO la volta scorsa … non si è fermato regolarmente», poi «SERVIZIO Windows segnala …» | Il PC si era spento di colpo o bloccato; segue quello che ha annotato Windows |
| «SERVIZIO fermato: il PC si spegne o si riavvia» | Spegnimento o riavvio regolare di Windows |
| «SCHERMO monitor virtuali messi in fila…» | I monitor virtuali sono stati risistemati a destra degli altri |
| «VIDEO banda adattata alla linea: …» | La qualità automatica ha cambiato la banda del video |
| «SCHERMO ultimo minuto …» | Ogni minuto: fotogrammi, dati mandati, processore e memoria del programma e di ffmpeg |
| «INGRESSO …» | Mouse e tastiera: comandi arrivati ma non eseguiti, puntatore fermo, solo visione |
| «SESSIONE «Disconnetti» premuto su questo PC: lo chiedo al servizio di Windows» e «SERVIZIO «Disconnetti» premuto nel programma dell'utente…» | **Disconnetti** premuto con il servizio, e il servizio che lo riceve (dalla 0.7.6) |
| «SESSIONE chiusura con …: la pulizia non è finita in 8 s, chiudo lo stesso» | Alla chiusura qualcosa si era bloccato (spesso il processo di sistema): la sessione è chiusa lo stesso |
| «SESSIONE … non manda più niente da … s: la chiudo come caduta» | Dall'altro PC non arrivava più niente da 90 s |
| «AIUTO il processo di sistema non risponde (…)», «AIUTO processo di sistema appeso (pid …) chiuso…» | Il processo che cattura lo schermo e muove il mouse si era bloccato; riparte da solo |
| «SERVIZIO nessun collegamento in arrivo in corso: tolgo il riquadro «comandato da» rimasto aperto» | Riquadro rimasto senza sessione, tolto dopo il controllo con il servizio |

Per segnalare un problema apri una [issue](https://github.com/ic8tem/IP-DESK-CTRL/issues) allegando il `sessioni.log` di **entrambi** i PC.

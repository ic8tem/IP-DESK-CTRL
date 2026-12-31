# IP-DESK-CTRL — istruzioni per Claude Code

Desktop remoto cifrato (.NET 8 + Avalonia 11.2.3) per Windows, macOS, Linux, Raspberry Pi e Android.
Autore: Costantino Cerrotta IC8TEM. Rispondere sempre in **italiano**.

## Regole dell'autore (vincolanti)
- **Compilare sì, pubblicare solo quando lo dice lui.** Le compilazioni di prova si fanno liberamente; la pubblicazione di una versione solo dopo il suo «sì / pubblica».
- Quando ci sono errori di compilazione: correggere e ricompilare senza chiedere.
- Le piccole correzioni che riparano un peggioramento della grafica si possono pubblicare in autonomia.
- Le migliorie fatte di propria iniziativa vanno segnate con un commento nel codice: `// (miglioria di Claude) …`.
- Mai mettere nel repository la chiave di firma Android.
- Non toccare altri repository se non richiesto.
- Durante una compilazione su GitHub Actions controllarne lo stato ogni 15 minuti (ogni 10 se si cercano fallimenti).
- Annunci su Facebook/YouTube sempre bilingui (italiano + inglese); non nominare MSHV-IC8TEM.
- Attenzione: `hhj520` / `gh.hhj520.top` è un trojan che imita GitHub.

## Rami e compilazioni
- Lavoro sul ramo **`lavoro`**; le release escono da **`main`**.
- Prima di tutto sempre `git pull --no-rebase`: la CI fa commit propri (Flathub, winget, Homebrew, Scoop, «Schermata per Flathub [skip ci]») e altre sessioni pubblicano.
- Compilazione di prova: `gh workflow run 413958495 --ref lavoro`, poi verificare che l'`headSha` del run sia il commit giusto.
- Wiki senza release (dal 28/12/2026, voluto dall'autore: «fai tutto in automatico»): `gh workflow run 413958495 --ref lavoro -f wiki=true`; il job `wiki` pubblica `docs/wiki` di `lavoro` (da questa sessione non si può spingere direttamente sul repository della wiki). Finito il job si può annullare il resto della compilazione. Il sito ic8tem.github.io copia la wiki da solo ogni 3 ore (o subito con `gh workflow run aggiorna-link.yml -R ic8tem/ic8tem.github.io`).
- Le macchine Mac di GitHub a volte non arrivano (job `osx-*` annullato dopo 15 minuti in coda): `gh run rerun <id> --failed`.
- Un push su `main` fa partire la compilazione completa **e la release**: non spingere su `main` per sbaglio (per i soli file di servizio usare `lavoro`).

## Procedura di pubblicazione (solo dopo il sì dell'autore)
1. Aumentare `VERSION` (es. 0.6.0 → 0.6.1).
2. Voce in `README.md` (`### x.y.z — giorno mese anno`) e in `docs/wiki/Storia-delle-versioni.md` (`## x.y.z — giorno mese anno`), sopra la precedente.
3. Unire `lavoro` in `main`; `git push origin main` e `git push -f origin main:refs/heads/v0.7.x` (dalla 0.7.0; prima `v0.6.x` e `v0.5.x`); riallineare `lavoro` a `main`.
4. Seguire il run 413958495 su `main` (controllare `headSha`).
5. Verificare la release: `gh api repos/ic8tem/IP-DESK-CTRL/releases/tags/vX.Y.Z -q '.assets|length'` → **35** file.
6. Archivio APT (dalla 0.7.0): il job `apt` riscrive il ramo `apt` (solo l'ultima versione) con i .deb della release, firmato con il segreto `APT_GPG_KEY` (chiave pubblica in `packaging/linux/ip-desk-ctrl-archive-keyring.gpg/.asc`). Controllo: `gh api repos/ic8tem/IP-DESK-CTRL/branches/apt -q .commit.commit.message`. Senza il segreto il .deb non aggiunge la sorgente APT. La chiave privata non va mai nel repository.

## Traduzioni
- 38 lingue: italiano nel codice (`L.T("…")`, `L.F("…", …)`), le altre in `src/IpDeskCtrl/Lang/*.json` (37 file, chiave = testo italiano).
- Ogni nuovo testo dell'interfaccia va aggiunto in **tutti** i 37 file JSON (indentazione 1, `ensure_ascii=False`).

## Lavori in sospeso (dicembre 2026)
- **Monitor virtuali** (0.6.0): da provare sul mini PC di IW2DNI (numero 630 705 7520), che ha già 3 monitor virtuali di un driver esterno.
- **winget**: richiesta aperta microsoft/winget-pkgs #494888 (serve la firma del CLA da parte dell'autore).
- **Flathub**: NON aprire richieste con l'IA (regola di Flathub, AGENTS.md del loro repository). Fork `ic8tem/flathub`, ramo `io.github.ic8tem.IP-DESK-CTRL`, pronto ma senza richiesta.
- «Schermo nero» dopo il collegamento dal telefono in rete mobile verso 727 747 6528: serve il registro completo da «SESSIONE» in poi. Router di casa (192.168.68.x, TP-Link Deco?) senza UPnP: consigliato attivarlo.
- Pulsante Start sui monitor virtuali (0.6.4: puntatore corretto con SetCursorPos): da confermare con una prova reale.
- Drag & drop verso il proprio PC (0.5.41): da confermare con una prova reale; nel registro le righe «TRASCINAMENTO lasciato…».
- **0.7.1**: con il servizio di Windows la 0.7.0 creava mouse e tastiera prima del processo di sistema (sessione 0, non comandavano) e diceva «PC bloccato» per errore; il controllo del mouse ora è sul PC comandato (`NoteMove`/`CheckInput` in HostSession, registro «INGRESSO … puntatore resta fermo…»), il visore non manda più InputReset. Da confermare con una prova reale col servizio.
- **0.7.0 da confermare**: mouse che non comanda di IK7IMK (comandato 816 979 7208, visore 007 654 8381): nel registro «INGRESSO…», «comandi N» nella riga dei minuti, ripresa automatica (InputReset 0xA8/InputStatus 0xA9). Ctrl+C sul PC remoto → Ctrl+V qui per i file. Trascinamento sulla Scrivania da Mac/Linux.

- **0.7.6 da confermare** (IK0NHT, PC 727 747 6528 con il servizio, comandato da 000 185 9409 IC8TEM-QRL): «Disconnetti» che chiude sempre (righe «SESSIONE «Disconnetti» premuto…», «SERVIZIO «Disconnetti» premuto…», eventuale «SESSIONE chiusura … la pulizia non è finita in 8 s»), processo di sistema appeso (righe «AIUTO il processo di sistema non risponde…»), sessioni mute chiuse dopo 90 s. Per la causa vera del 31/12 serve `dati\sessioni.log` di quel PC tra le 12:30 e le 13:15.
- **0.7.5 da confermare** (IW2DNI, IK7IMK): «Collegati» su una finestra già aperta che si ricollega (`ReconnectIfIdle`); avviso «Windows si spegne o si riavvia» (Resume 2) con rientro automatico; attesa leggera del PC spento (righe «SESSIONE … non risponde: aspetto che torni in linea»); sessione scollegata da Desktop remoto riportata sullo schermo dal servizio (riga «SERVIZIO la sessione N di … era scollegata»); monitor virtuali in fila (riga «SCHERMO monitor virtuali messi in fila»).

## Già presenti (non rifarli)
Lavagna sullo schermo (`DrawOverlay.cs`), registrazione MP4, chat, barra dei tasti speciali su Android, comando del telefono Android (Accessibilità), ricollegamento automatico, registro «Accessi a questo PC» (`AccessLog.cs`, 0.5.43); nella 0.6.0: monitor virtuali + finestre ⧉, stampa remota (`Printing.cs`), avvisi sul telefono (`WatchCheck.cs`, `WatchJob.cs`), ripresa dei file, immagini negli appunti; nella 0.6.4: «Sposta un programma su un nuovo monitor virtuale» (`WinWindows.cs`, messaggi 0xA5–0xA7, cap `vddmove`); nella 0.7.0: «Disinstalla ffmpeg» (`--togli-ffmpeg`), riquadro «comandato da» anche col servizio, controllo del mouse con ripresa e motivo (0xA8/0xA9, cap `inputcheck`), avviso degli altri collegati (0xAA, cap `others`), chiusura dei collegamenti inattivi (`IdleLimitMin`/`IdleNoLimit`, domanda all'avvio), avviso risoluzione 4K, avviso relè MQTT, registro di 30 giorni, archivio APT; nella 0.7.2: sloveno (38 lingue); nella 0.7.4: pulsante «Appunti» per PC (`ClipShare`, messaggio 0xAB, cap `clipshare`, `ClipShareOff`), inattività contata solo a finestra nascosta (`WinCover.cs`), Media Foundation trattato come Quick Sync con sola grafica Intel (`IntelOnlyGpu`), H.264 prima dei riquadri (`_deadCodecs`); nella 0.7.5: «Collegati» su finestra già aperta (`ReconnectIfIdle`, `ActivateViewer` che la riporta davanti), avviso di spegnimento (`PrepareGoingDown`/`NotifyGoingDown`, Resume 2, `GoingDown`, `OnShutdown` del servizio, `SM_SHUTTINGDOWN`), attesa leggera (`WaitForPeerAsync`, anche dopo `WaitRebootAsync`), errore «PC spento o senza internet» con annuncio vecchio di 7 minuti, sessione RDP scollegata (`Launch.ReattachDisconnectedSession` nel servizio, `Win32.SessionDisconnected`/`TryReattachToConsole`/`DisconnectedNote`), router ricordato 15 minuti (`_noRouterUntil`, `_noPcpUntil`, `_probeFailUntil`), monitor virtuali in fila (`DisplayResizer.ArrangeVirtualInRow`, comando 31 `CmdArrangeVirtual`), mouse portato sul monitor più vicino (`SnapToMonitor`), isteresi di `_lanFast` e della banda in rete locale, segno `servizio-acceso.marker` con `LogUncleanStop`; nella 0.7.6: chiusura della sessione limitata a 8 s anche se la pulizia si blocca (`SessionBase.Close`, `CloseWaitSeconds`), sessioni mute chiuse dopo 90 s (`StartSilenceWatch`, `SilenceLimit`), `HelperClient` senza attese infinite (`SendWaitMs`/`AskWaitMs`/`ByeWaitMs`, `_stuck`, `KillStuck` con `GetNamedPipeServerProcessId`), `Peer.CloseIncoming` in parallelo con attesa di 3 s, KICK del servizio in sottofondo e comando `STATE` (`ServiceClient.AskState`/`StateReplied`, `MainView.KickService`/`OnServiceState`, controllo ogni 30 s col riquadro aperto).

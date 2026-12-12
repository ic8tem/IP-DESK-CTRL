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
- Le macchine Mac di GitHub a volte non arrivano (job `osx-*` annullato dopo 15 minuti in coda): `gh run rerun <id> --failed`.
- Un push su `main` fa partire la compilazione completa **e la release**: non spingere su `main` per sbaglio (per i soli file di servizio usare `lavoro`).

## Procedura di pubblicazione (solo dopo il sì dell'autore)
1. Aumentare `VERSION` (es. 0.6.0 → 0.6.1).
2. Voce in `README.md` (`### x.y.z — giorno mese anno`) e in `docs/wiki/Storia-delle-versioni.md` (`## x.y.z — giorno mese anno`), sopra la precedente.
3. Unire `lavoro` in `main`; `git push origin main` e `git push -f origin main:refs/heads/v0.6.x` (dalla 0.6.0; prima `v0.5.x`); riallineare `lavoro` a `main`.
4. Seguire il run 413958495 su `main` (controllare `headSha`).
5. Verificare la release: `gh api repos/ic8tem/IP-DESK-CTRL/releases/tags/vX.Y.Z -q '.assets|length'` → **35** file.

## Traduzioni
- 37 lingue: italiano nel codice (`L.T("…")`, `L.F("…", …)`), le altre in `src/IpDeskCtrl/Lang/*.json` (36 file, chiave = testo italiano).
- Ogni nuovo testo dell'interfaccia va aggiunto in **tutti** i 36 file JSON (indentazione 1, `ensure_ascii=False`).

## Lavori in sospeso (dicembre 2026)
- **Monitor virtuali** (0.6.0): da provare sul mini PC di IW2DNI (numero 630 705 7520), che ha già 3 monitor virtuali di un driver esterno.
- **winget**: richiesta aperta microsoft/winget-pkgs #494888 (serve la firma del CLA da parte dell'autore).
- **Flathub**: NON aprire richieste con l'IA (regola di Flathub, AGENTS.md del loro repository). Fork `ic8tem/flathub`, ramo `io.github.ic8tem.IP-DESK-CTRL`, pronto ma senza richiesta.
- Drag & drop verso il proprio PC (0.5.41): da confermare con una prova reale; nel registro le righe «TRASCINAMENTO lasciato…».

## Pronti per la 0.6.4 (sul ramo `lavoro`, compilati, NON pubblicati: aspettare il «sì» dell'autore)
- Perforazione UDP con NAT simmetrico dall'altra parte (telefono su rete mobile/CGNAT): oltre alle 32 porte previste si bussa
  anche alle 1024 porte vicine a quella vista dallo STUN, 48 per giro (`UdpLink.PunchAsync`). Prova riuscita: run 48867929391.
- Da capire: «schermo nero» dopo il collegamento dal telefono in rete mobile verso 727 747 6528 (serve il registro completo
  da «SESSIONE» in poi). Il router di casa (192.168.68.x, probabilmente TP-Link Deco) non fa UPnP: consigliato attivarlo.

## Già presenti (non rifarli)
Lavagna sullo schermo (`DrawOverlay.cs`), registrazione MP4, chat, barra dei tasti speciali su Android, comando del telefono Android (Accessibilità), ricollegamento automatico, registro «Accessi a questo PC» (`AccessLog.cs`, 0.5.43); nella 0.6.0: monitor virtuali + finestre ⧉, stampa remota (`Printing.cs`), avvisi sul telefono (`WatchCheck.cs`, `WatchJob.cs`), ripresa dei file, immagini negli appunti.

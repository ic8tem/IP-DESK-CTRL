# Primo collegamento

## Il numero

Al primo avvio il programma crea la chiave crittografica del dispositivo e ne ricava un **numero di 10 cifre** (per esempio `482 913 0675`). Il numero **non cambia mai**, nemmeno aggiornando il programma: comunicalo una volta a chi deve collegarsi.

Accanto al numero c'è il pulsante **QR**: mostra il numero come codice QR, che il telefono legge con **Inquadra QR**.

## Collegarsi a un PC

1. Scrivi il numero del PC remoto (gli spazi non contano).
2. Premi **Collegati**.
3. Sul PC remoto compare la richiesta: chi è lì sceglie se concedere **mouse e tastiera** o **solo la visione**. Se nessuno risponde entro 60 secondi la richiesta è rifiutata.
4. Si apre la finestra con lo schermo del PC remoto e la [plancia di comando](Plancia-di-comando).

Se la finestra di quel PC è già aperta, **Collegati** la riporta davanti, anche se era ridotta a icona o rimasta su un monitor che non c'è più; se il collegamento era finito, si ricollega subito (dalla 0.7.5).

Mentre un PC è comandato, su di esso compare il riquadro **«Questo PC è comandato da…»**, sempre in primo piano, con **Disconnetti** e l'interruttore di mouse e tastiera: chi è al PC può riprendere il controllo in ogni momento. Il riquadro si sposta tenendo premuto il tasto sinistro; **–** lo riduce a una riga e **+** lo riapre. Posizione e riduzione restano per i collegamenti successivi. Compare anche quando il collegamento passa dal [servizio di Windows](Servizio-di-Windows); se l'hai perso di vista, **Mostra il riquadro** nella finestra principale lo riporta davanti.

## Più persone collegate insieme

Mentre qualcuno comanda un PC, fino a **4 altri** possono collegarsi **insieme** e comandarlo anche loro: mouse, tastiera, appunti, file e tutto il resto, come il primo. Sul PC compare la richiesta «vuole collegarsi a questo PC insieme a …», da accettare come le altre; i numeri con accesso senza conferma entrano da soli (con la password, se c'è). Mouse e tastiera sono condivisi: se due li muovono nello stesso momento, vince l'ultimo movimento.

La finestrella «Questo PC è comandato da…» dice quanti altri sono collegati; l'interruttore di mouse e tastiera vale per tutti e **Disconnetti** chiude tutti. Se il primo esce, la finestrella passa al successivo. Chi comanda vede «Al PC remoto è collegato anche…» e un avviso quando un altro si scollega. In Impostazioni si può togliere *Mentre uno comanda, altri possono collegarsi e comandare insieme*.

Chi guarda vede lo schermo scelto da lui (può cambiare monitor e qualità per sé) e sente l'audio, se acceso.

## Storico, rubrica e alias

La schermata principale mostra lo **storico dei collegamenti**, sia quelli fatti da te sia quelli ricevuti, con data, durata e sistema operativo. Il **pallino verde** indica che il PC è in linea in questo momento.

- **Doppio clic** su una riga per ricollegarti.
- Dal menu **`···`** della riga puoi:
  - dare un **Alias** al numero (es. «PC stazione», «Portatile Mario»);
  - **Metti in un gruppo…** (es. Stazione, Ufficio, Famiglia);
  - **Consenti di entrare in questo PC senza conferma** (vedi [Accesso senza conferma](Accesso-senza-conferma));
  - **Accendi (Wake-on-LAN)** un PC spento;
  - sul telefono, **Avvisami se si spegne, si riaccende o rifiuta una richiesta** (vedi [Android](Android#avvisi-sul-telefono));
  - **Togli dallo storico**.

La casella **Cerca per nome, numero o gruppo** filtra lo storico; si può ordinare per **Ultimo collegamento**, **Nome** o **In linea prima**, e per ogni gruppo si vede quanti PC sono in linea.

Il pulsante **Accessi a questo PC** elenca chi si è collegato a questo PC, quando, per quanto e da dove (UDP, TCP o relè), e chi è stato rifiutato e perché, con ricerca, «Solo i rifiutati» e totali. Tiene l'ultimo anno.

## Se il collegamento cade

La finestra resta aperta e il visore **si ricollega da solo**: riprova per 30 minuti, e subito quando cambia la rete (per esempio il portatile che passa a un altro Wi-Fi).

Se il PC remoto non si fa più sentire sui server MQTT da oltre 7 minuti, di solito è spento, bloccato o senza internet. Allora il visore smette i tentativi completi e **aspetta che torni in linea**, guardando solo i server MQTT: ogni 15 secondi per i primi 10 minuti, poi ogni minuto, fino a 24 ore. Appena il PC ricompare si ricollega; **Riprova ora** prova subito. Lo stesso succede dopo 30 minuti di tentativi a vuoto (dalla 0.7.5).

I due PC si mandano un controllo ogni 2 secondi. Se dall'altro non arriva più niente per 90 secondi, il collegamento si considera caduto anche quando la rete non dà errori, per esempio passando dal relè MQTT o dal solo UDP (dalla 0.7.6): sul PC comandato sparisce il riquadro «comandato da» e il visore si ricollega da solo.

### Il PC remoto si spegne o si riavvia

Quando Windows si spegne o si riavvia sul PC comandato (dal menu Start, per un aggiornamento…), chi lo comanda riceve l'avviso **«Il PC remoto si spegne o si riavvia»**. La finestra aspetta e **rientra da sola** appena il PC torna: per 10 minuti senza conferma, con il permesso di prima (mouse e tastiera o solo visione). Serve la 0.7.5 su tutti e due i PC. Se dopo il riavvio nessuno fa l'accesso a Windows, il PC torna raggiungibile solo con il [servizio di Windows](Servizio-di-Windows).

## Collegamenti inattivi

A ogni avvio il programma chiede dopo quanto tempo (ore e minuti, di serie 1 ora) un collegamento verso un altro PC lasciato inattivo si chiude da solo; con **Nessun limite (non chiederlo più all'avvio)** non lo chiede più.

Il tempo conta solo mentre la finestra del collegamento **non si vede** (ridotta a icona, nascosta o coperta del tutto da altre finestre; sul telefono, app in secondo piano) e nessuno usa mouse, tastiera o tocco. Finché la finestra si vede il collegamento non si chiude: si può tenere d'occhio la stazione quanto si vuole. Un minuto prima compare un avviso con **Resta collegato**. Si cambia in Impostazioni › **Collegamenti inattivi**.

## Chiudere e riaprire la finestra

La **X** in alto a destra **non chiude** IP-DESK-CTRL: nasconde la finestra e il programma resta attivo, con la sua icona vicino all'orologio (su macOS nella barra dei menu in alto). Il PC resta raggiungibile col suo numero e i collegamenti aperti continuano.

- **Riaprire**: clic sull'icona, oppure avvia di nuovo IP-DESK-CTRL dal menu o dal desktop (si riapre la finestra di quello già attivo, non ne parte un secondo).
- **Uscire davvero**: clic destro sull'icona › **Esci da IP-DESK-CTRL**, oppure Impostazioni › **Esci dal programma**. Da quel momento il PC non è più raggiungibile (salvo il [servizio di Windows](Servizio-di-Windows)).

La prima volta che chiudi la finestra un avviso lo ricorda.

## Impostazioni principali

- **Accetta richieste di collegamento a questo PC** — se la togli, nessuno può collegarsi.
- **Proponi di consentire mouse e tastiera** — scelta proposta nella richiesta di consenso.
- **Manda l'audio di questo PC a chi si collega** / **Ascolta l'audio dei PC a cui ti colleghi**.
- **Tema** dei colori e **Lingua**.
- **Plancia del collegamento**: in alto al centro, a sinistra o a destra.
- **Collegamenti inattivi**: dopo quanto si chiudono, oppure nessun limite.
- **Password per l'accesso senza conferma**.
- **Apri cartella dati**, **File ricevuti**, **Informazioni e licenze**, **♥ Sostieni il progetto**, **Esci dal programma**.

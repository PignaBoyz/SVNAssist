# Collaudo SVNAssist 0.9.0 (pre-release)

Segna per ogni prova **OK**, **KO** o **Saltato**; nei KO scrivi: cosa fai, cosa succede, cosa ti aspettavi. Parti dall'alto: le prime prove sono le piu' rischiose.

Prima di partire: **fai le prove su una working copy di prova**, o con tutto committato. Installa la VSIX della release (se hai una VSIX `0.8.x.N` o `0.9.0.N` della CI, disinstallala prima).

## Correzioni di questa build (da provare per prime)

| # | Cosa fare | Risultato atteso |
|---|---|---|
| N1 | Modifica, committa, chiudi VS e rientra. | Il tuo commit non risulta “da scaricare”. |
| N2 | Un collega committa, poi committi tu; premi per vedere le revisioni in arrivo. | Compare solo la sua. |
| N3 | Apri il Log con revisioni che hanno un work item. | Etichetta del work item leggibile, nessuna scritta “sei qui”. |
| N4 | Work item nel messaggio, stato lasciato aperto. | Caselle **Link** e **Commento** presenti e spente. |
| N5 | Scegli uno stato risolto o chiuso. | Le due caselle si spuntano da sole. |
| N6 | Commit con le due caselle spuntate, su un work item che ha già un link a revisione messo a mano. | Un solo link a revisione; commento “… risolta dalla revisione rN del ramo X.”; gli altri link restano. |
| N7 | Ripeti con un secondo commit sullo stesso work item. | Link e commento sostituiti, non duplicati. |

## A. Rinomina e sposta (nuovo, tocca i tuoi file)

| # | Cosa fare | Risultato atteso |
|---|---|---|
| A1 | Rinomina in Esplora soluzioni un file versionato **aperto e salvato**. | Nessun avviso strano, il file resta aperto col nome nuovo; in Changes compare lo spostamento (non "!" + "?"). |
| A2 | Rinomina un file **aperto con modifiche non salvate**. | Le modifiche **non si perdono**. In Changes restano "!" e "?"; salva, seleziona le due righe > **Ripara spostamento**. |
| A3 | Rinomina una classe con il refactoring di VS (cambia anche il nome del file). | Come A1. |
| A4 | Dopo A1 fai commit, poi **Show Log** e blame sul nome nuovo (togli "Ferma alla copia/rinomina"). | Si vede tutta la storia di prima. |
| A5 | Rinomina una **cartella** con dentro file, anche modificati; poi commit. | Lo spostamento resta unico. Se il commit dice "out of date": SVN Update e ripeti il commit. |
| A6 | Sposta un file trascinandolo in un'altra cartella del progetto, anche nuova. | Come A1. |
| A7 | Cambia **solo maiuscole/minuscole** del nome di un file. | Il file resta uno, col nome nuovo. |
| A8 | Rinomina da Esplora file di Windows, poi **Ripara spostamento**. | La storia viene conservata. |
| A9 | Rinomina un file non versionato. | Non succede nulla di diverso da prima. |
| A10 | Dopo un **Revert** di massa, rinomina un file, poi usa **Ripristina modifiche**. | Il ripristino e' ancora disponibile (se un file e' stato spostato, lo segnala). |

## B. Barre di modifica nell'editor (nuovo)

| # | Cosa fare | Risultato atteso |
|---|---|---|
| B1 | Con il pannello SVN gia' attivo apri un file modificato. | Barre verdi (aggiunte), blu (modificate), triangolo rosso (cancellate) sulle righe giuste. |
| B2 | Apri un file **non modificato**, anche con accenti o salvato non in UTF-8, o con `$Id$`. | **Nessuna** barra. |
| B3 | Scrivi velocemente in un file grande (oltre 5.000 righe), meglio su un PC vecchio. | Nessun ritardo nella digitazione; le barre arrivano dopo una breve pausa. |
| B4 | Click su una barra, poi tasto destro > **Annulla questa modifica**. | Mostra le righe di prima; annulla solo quel blocco, dopo conferma. |
| B5 | Commit, Update, Revert con il file aperto. | Le barre si aggiornano. |
| B6 | Apri 10 file insieme e guarda Gestione attivita'. | Pochi `svn.exe`, uno alla volta, poi nessuno. |
| B7 | Lascia VS fermo, poi scrivi senza salvare. | Nessun `svn.exe`. |
| B8 | Apri un diff, il blame e il Log insieme alle barre; prova zoom, regioni chiuse, a capo automatico. | Nessuna sovrapposizione; nessuna barra nei diff. |
| B9 | Modalita' leggera accesa, riapri un file. | Nessuna barra. |
| B10 | Disattiva i glifi SCC, riavvia, apri un file senza aprire pannelli SVN. | Nessuna barra (SVNAssist non e' attivo): dopo aver aperto SVN Changes compaiono cliccando nell'editor. |

## C. File cambiato sul server (nuovo)

| # | Cosa fare | Risultato atteso |
|---|---|---|
| C1 | Modifica un file; da un'altra copia committa lo stesso file; torna in VS e attendi il controllo (o riapri VS). | Segno "cambiato anche sul server" sul file. |
| C2 | SVN Update. | Il segno sparisce. |
| C3 | File modificato che nessun altro ha toccato. | Nessun segno. |
| C4 | Modalita' leggera accesa. | Nessun segno (previsto). |

## D. Pannello piu' compatto (nuovo)

| # | Cosa fare | Risultato atteso |
|---|---|---|
| D1 | Pannello stretto: guarda la barra in alto. | Una riga sola; **Merge** e' nel menu ⋯. |
| D2 | **Tools > Options > SVNAssist**: cambia il tema senza uscire da VS. | Il pannello cambia **subito** (se no, segnalo: rimetto le voci nel menu). |
| D3 | Provoca un conflitto di testo. | Una riga con **Apri editor di merge** e **Segna come risolto**; aprendo la riga: **Risolvi come** e file di appoggio. |
| D4 | Log: pulsante **Filtri**, applica un filtro, poi **Azzera**. | I filtri si aprono, restano visibili se attivi, **Azzera** li toglie. |
| D5 | Con e senza Azure attivo. | Le tab compaiono solo con Azure attivo. |

---

# Prove delle versioni 0.8.0 e 0.8.1 (mai provate in Visual Studio)

Nota 0.9.0: nelle prove sotto, **Merge** si apre dal menu ⋯ e la versione da installare e' la 0.9.0.

## 0.8 · 1. Installazione e opzioni

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 1 | Disinstalla la versione precedente, installa `SVNAssist.vsix`, riavvia VS. | Si installa senza errori. |
| 2 | Strumenti > Opzioni > SVNAssist. | Opzioni moderne dentro la finestra di VS, nessun popup. Le impostazioni di prima (provider AI, layout repository, ecc.) ci sono ancora. |
| 3 | Cambia un'opzione, chiudi e riapri VS. | L'opzione resta salvata. |

## 0.8 · 2. Show Log della riga

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 4 | Su una riga di codice: tasto destro > **SVN: Show Log for Selected Lines**. | Si apre il Log già sulla revisione che ha toccato la riga per ultima; il diff mostra solo il blocco della riga. |
| 5 | Stessa cosa su una riga nata su un altro ramo ed entrata con un merge (anche a catena). | Il Log mostra i merge fino alla prima revisione che non è un merge, già selezionata. **Mostra tutta la storia** le cerca tutte ed è annullabile. |
| 6 | Seleziona un blocco di più righe e ripeti, poi **Mostra tutta la storia**. | Prima l'ultima modifica, poi tutte le revisioni delle righe. |
| 7 | Riga modificata in locale e non committata. | Il Log lo segnala (modifica solo locale) senza errori. |

## 0.8 · 3. Log

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 8 | Apri lo Show Log globale. | La revisione in cui sei è evidenziata (barra verde e numero), senza scritte. |
| 9 | Muoviti tra le revisioni con frecce e clic, anche velocemente. | Selezione immediata, nessun salto né blocco. |
| 10 | Nel Log cambia il tema: segue l'estensione / chiaro / scuro. | Cambia solo la finestra del Log; la scelta resta dopo il riavvio. |

## 0.8 · 4. Blame

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 11 | Clicca il blame nella barra in basso. | Accanto alle righe compaiono autore e revisione; il pulsante appare attivo. |
| 12 | Riclicca. | Il blame si spegne (nessun costo quando è spento). |
| 13 | Tasto destro su una riga > **SVN: Who Changed This Line**. | Si accende il blame nell'editor, con i secondi di attesa. |
| 14 | Con il blame acceso modifica il file senza salvare. | Il blame resta allineato alle righe giuste. |
| 15 | Menu del margine: Show Log della riga, Ricalcola, Spegni. | Ogni voce fa quello che dice. |

## 0.8 · 5. Update to revision

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 16 | Nel Log: tasto destro su una revisione vecchia > **Update to revision** (working copy). | La working copy va a quella revisione e l'evidenza si sposta. |
| 17 | Stessa cosa su un singolo file. | Cambia solo quel file. |
| 18 | SVN Update normale. | Si torna all'ultima revisione. |

## 0.8 · 6. Azure DevOps: configurazione

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 19 | Con `az login` già fatto: Changes > menu > **Collega Azure DevOps…** | Sceglie da sola Azure CLI, mostra “Accesso come …”, organizzazione e progetto in tendina (scelti da soli se ce n'è uno solo). |
| 20 | Su un PC senza Azure CLI: scegli Azure CLI e premi Verifica. | Controllo rosso con “Come sistemare”: `winget install --id Microsoft.AzureCLI -e` con **Esegui** e **Copia**. |
| 21 | Premi Esegui, completa l'installazione, poi **Accedi (az login)** e **Ho fatto, ricarica**. | Accesso riconosciuto, tendine piene. |
| 22 | Prova con un token PAT (Work Items: Read & write). | Quattro controlli verdi. |
| 23 | PAT scaduto o sbagliato. | “Come sistemare”: pulsante per creare un nuovo token. |
| 24 | Accesso Windows senza client id. | Spiega di chiedere il client id all'IT e che intanto si può usare Azure CLI. |
| 25 | Utente che può leggere ma non modificare. | Controllo scrittura rosso: cosa chiedere all'amministratore del progetto. |
| 26 | **Attiva integrazione**. | Sotto il messaggio di commit compare la riga Work item. |

## 0.8 · 7. Azure DevOps: commit

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 27 | Scrivi un numero nella casella Work item e premi Cerca. | In cima al messaggio: `Bug N - titolo` e il link. |
| 28 | Scrivi `#` nel messaggio. | Tendina con i tuoi work item aperti; Invio sceglie, Esc chiude. |
| 29 | Genera o migliora il messaggio con l'AI dopo aver collegato il work item. | L'intestazione del work item resta intatta. |
| 30 | Apri “Stato dopo il commit”. | Stati letti da Azure, con gli stati intermedi; quelli non permessi sono disattivati con il motivo. |
| 31 | Commit con uno stato scelto. | Su Azure: stato cambiato; se è risolto o chiuso, link alla revisione e commento; riepilogo nella barra di stato. |
| 32 | Commit con uno stato bloccato da una regola. | Avviso; nessun link e nessun commento. |
| 33 | Apri il link dal work item in Azure. | Porta alla revisione nel repository. |
| 34 | Collega Bug A, committa; poi ricollega Bug A da un'altra revisione. | Il link su Azure punta alla revisione nuova (sostituito, non duplicato). |

## 0.8 · 8. Azure DevOps: rami collegati

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 35 | **SVN Branch/Tag…**: crea un branch con il numero di una feature in “Work item del ramo” e “Passa subito al nuovo branch”. | Dopo lo switch, accanto al nome del ramo: `Feature N · stato · da committare`. In Changes compare il file `.svnassist-…` del ramo (nascosto in Esplora risorse). |
| 36 | Fai un commit qualsiasi sul ramo, anche scegliendo solo alcuni file. | Il file del ramo entra nello stesso commit, nessun commit apposta. Il messaggio non riceve “Feature N” automatico. |
| 37 | Clic sull'etichetta del ramo. | Dialogo “Collega il ramo”: numero, i tuoi work item, Ramo di rilascio, Nessun collegamento. |
| 38 | Collega a mano un ramo esistente (creato senza estensione). | Etichetta aggiornata; il collegamento entra nel prossimo commit. |
| 39 | Segna `core19` (o trunk) come **Ramo di rilascio**. | Etichetta “ramo di rilascio”. |
| 40 | Sul ramo collegato, collega nel commit un **altro** work item (Bug). | Il commit ha intestazione, link e stato del bug; la feature del ramo non viene toccata. |
| 41 | Porta la feature a Resolved/Closed su Azure, poi fai un commit sul ramo. | Avviso “la feature è già chiusa” con Committa comunque / Annulla. |
| 42 | Torna sul ramo di origine, **Merge** dell'intero ramo feature (rientro completo). | Sopra il messaggio: “Rientro completo di … chiudere Feature N?” con **Prepara la chiusura** / **No**. |
| 43 | Prepara la chiusura e committa. | Messaggio con intestazione e link; stato di consegna preselezionato (Resolved/To Test o simile). Su Azure: link alla revisione del merge e stato cambiato. |
| 44 | Merge di **singole revisioni** del ramo feature. | Nessuna proposta di chiusura. |
| 45 | Merge dal ramo principale **verso** il ramo feature (allineamento). | Nessuna proposta di chiusura. |
| 46 | Merge del ramo rientrato verso un terzo ramo (es. core19 → core20). | Nessuna proposta e nessun link aggiunto ai work item delle revisioni portate. |
| 47 | Crea `core20` da `core19` (che è ramo di rilascio). | `core20` non eredita il ruolo: etichetta “Collega work item”. |
| 48 | Merge fatto da un collega senza estensione. | Nessun errore; il messaggio resta leggibile, nessun link creato. |

## 0.8 · 9. Chi non ha l'estensione

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 49 | Apri in TortoiseSVN il log di un commit fatto con Azure. | Messaggio leggibile: `Bug N - titolo`, link, testo. |
| 50 | Apri un file `.svnassist-…` con un editor. | Una riga comprensibile (`/branches/x = 81018`, `= rilascio`). |

---

Note per chi collauda: la configurazione automatica di Azure (prove 19–25) e il rientro dei rami (42–46) non sono ancora stati provati contro un Azure DevOps vero: sono i primi punti da guardare.

## 0.8 · 10. Correzioni 0.8.1

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 51 | Spegni il blame (o chiudi l'editor) mentre calcola su un file grande. | In Gestione attività non resta `svn.exe`. |
| 52 | Annulla un commit, una creazione di branch e un'anteprima di merge. | Si fermano; il messaggio resta e dice cosa controllare. |
| 53 | Commit togliendo la spunta **Link**. | Nessun link aggiunto sul work item. |
| 54 | Cambia la lingua dal menu, esci da VS e rientra. | La lingua resta. |
| 55 | Tema chiaro: guarda tab e schede Azure e la finestra di avanzamento. | Leggibili, senza sfarfallii. |
| 56 | Dopo l'aggiornamento apri Tools > Options > SVNAssist. | Impostazioni e chiavi salvate ci sono ancora. |

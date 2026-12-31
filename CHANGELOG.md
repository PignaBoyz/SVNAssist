# Changelog

Elenco delle modifiche di SVNAssist per versione, dalla più recente alla più vecchia. I nomi di pulsanti, menu e finestre sono quelli dell'interfaccia, in inglese.

## 0.9.6 (2026-12-31)

Contenuti: switch con chiusura e riapertura della solution, Azure DevOps che si attiva da solo, scorciatoie di Visual Studio nei pannelli, cleanup con file in uso.

Installazione: sostituisce la 0.9.5.

### Novità

- **Switch: la solution si chiude e si riapre.** Prima: Visual Studio teneva aperti i file del progetto, lo switch poteva fermarsi a metà e la solution non si aggiornava. Ora: SVNAssist chiude la solution (Visual Studio chiede di salvare), cambia ramo e la riapre. È acceso all'inizio e si spegne in **Tools > Options > SVNAssist > Generale > Switch: chiudi e riapri la solution**.
- **Switch: cartelle rimaste sul disco.** Prima: le cartelle che il nuovo ramo non ha più, ma con dentro file non versionati (per esempio `bin` e `obj`), restavano senza avviso. Ora: alla fine dello switch SVNAssist le mostra ad albero e chiede se eliminarle (**Elimina** o **Tienile**). Quelle con conflitti non si toccano.
- **Azure DevOps si verifica e si attiva da solo.** Prima: bisognava premere **Verifica** e poi **Attiva integrazione**. Ora: i controlli partono da soli quando cambi un campo o completi l'accesso; se sono a posto l'integrazione si attiva, salvo che tu l'abbia spenta. Se manca Azure CLI, o manca solo l'accesso, la procedura lo dice.
- **Contenuto delle cartelle nuove.** Prima: di una cartella non versionata si vedeva solo il nome. Ora: sotto la cartella compaiono i file che contiene (al massimo 200), da leggere; le azioni restano sulla cartella.

### Correzioni

- **Scorciatoie di Visual Studio nei pannelli.** Prima: con il cursore in un pannello di SVNAssist, Ctrl+P, Ctrl+Q, F5 e le altre scorciatoie di Visual Studio non funzionavano. Ora: funzionano; copia, incolla, annulla e gli altri tasti di modifica restano al campo di testo.
- **Cleanup con un file in uso.** Prima: si fermava con l'errore tecnico di svn. Ora: riprova e, se il file resta occupato, dice qual è, quale programma lo tiene aperto (se Windows lo indica) e come proseguire.
- **Barre di modifica.** Prima: potevano non comparire negli editor normali di Visual Studio 2026. Ora: si escludono solo le finestre di confronto.
- **Icone dei file nelle cartelle nuove.** Prima: in Solution Explorer i file dentro una cartella non versionata sembravano senza modifiche. Ora: hanno l'icona dei file non versionati.
- **Impostazioni di Azure DevOps.** Prima: il progetto scelto poteva sparire tornando su Visual Studio. Ora: resta salvato.

## 0.9.5 (2026-12-24)

Contenuti: pacchetto per il Visual Studio Marketplace.

Installazione: sostituisce la 0.9.4.

### Modifiche

- **Pacchetto per il Visual Studio Marketplace.** Prima: il Marketplace rifiutava il file VSIX, perché non indicava la versione dell'SDK di Visual Studio. Ora: il file la indica. Le funzioni dell'estensione sono le stesse della 0.9.4.

## 0.9.4 (2026-12-24)

Contenuti: scheda dell'estensione, guida alle opzioni, demo a capitoli.

Installazione: sostituisce la 0.9.3.

### Novità

- **Scheda dell'estensione.** Prima: in **Extensions > Manage Extensions** SVNAssist non aveva icona e la descrizione era solo in italiano. Ora: ha un'icona, la descrizione in inglese, la licenza e i link al sito e alle novità di ogni versione.
- **Guida alle opzioni.** Una pagina web spiega le opzioni spente all'inizio, le funzioni che stanno nei menu e tutte le impostazioni: [Opzioni e funzioni nascoste](https://pignaboyz.github.io/SVNAssist/opzioni.html).
- **Demo nel browser.** È divisa in 6 capitoli e comprende update con riassunto AI, merge con conflitti di testo e ad albero, Azure DevOps, rami, shelve e cleanup: [apri la demo](https://pignaboyz.github.io/SVNAssist/demo/svnassist-demo.html?lang=it).

## 0.9.3 (2026-12-24)

Contenuti: ripristino di righe dal diff, menu SVN in Solution Explorer, scelta sui conflitti del merge, uso senza amministratore.

Installazione: sostituisce la 0.9.2.

### Novità

- **Menu SVN in Solution Explorer.** Su file, cartelle, progetti e solution, con il tasto destro: **Update**, **Update to revision...**, **Commit...**, **Revert...**, **Get lock...**, **Release lock**, **Cleanup**; sui file nuovi **Add to ignore list**.
- **Conflitti nel merge.** Prima: il merge si fermava sempre al primo conflitto. Ora: nel Log si sceglie tra “Fermati al primo” e “Applica tutto, risolvi alla fine”. Con la seconda si ferma solo se le revisioni rimaste toccano file già in conflitto.
- **svn incluso.** Prima: serviva installare svn sul PC. Ora: se non c'è, SVNAssist usa la copia inclusa; se c'è, usa quello installato.
- **Azure CLI senza amministratore.** Prima: l'installazione chiedeva i diritti di amministratore. Ora: il pacchetto ufficiale di Microsoft si scarica nella cartella dell'utente.

### Correzioni

- **Ripristino di righe dal diff.** Prima: nel diff con la versione BASE la freccia per ripristinare un blocco non compariva. Ora: compare, vale per il blocco o per le sole righe selezionate, salva il file e si annulla con Ctrl+Z.
- **Fine riga nel ripristino.** Prima: le righe ripristinate potevano avere un fine riga diverso dal resto del file. Ora: usano quello del file.
- **Diff di progetti e solution.** Prima: su `.csproj` e `.sln` si apriva quello della cartella. Ora: quello del file.
- **Revert di una cartella dal menu.** Prima: chiedeva conferma senza dire quali file toccava. Ora: li elenca e salva prima una copia delle modifiche (esclusi i file binari).
- **Operazioni sovrapposte.** Prima: i comandi di Solution Explorer potevano partire durante un merge o un commit. Ora: avvisano che c'è già un'operazione in corso.
- **Token e chiavi non copiabili.** Prima: Ctrl+C e Ctrl+X nei campi nascosti (token PAT, API key) copiavano il testo in chiaro. Ora: non lo copiano.
- **Commit dopo una rinomina di sole maiuscole.** Prima: poteva dare errore. Ora: riesce.
- **Working copy nella cartella temporanea.** Prima: aprendo un diff, i file di una working copy sotto la cartella temporanea di Windows potevano essere eliminati alla chiusura. Ora: si eliminano solo le copie create da SVNAssist.

## 0.9.2 (2026-12-11)

Contenuti: copia di branch e percorso, scorciatoie come in Windows nei campi di testo, Pagina su e giù.

Installazione: sostituisce la 0.9.1. Pre-release per il collaudo.

### Modifiche

- **Copia di branch e percorso.** Prima: il branch in alto e il percorso della working copy non si potevano copiare. Ora: accanto a ciascuno c'è un pulsante di copia; il menu del tasto destro (o il tasto Menu, o Maiusc+F10) offre **Copia il nome del branch** e **Copia il percorso locale della working copy**.
- **Scorciatoie come in Windows nei campi di testo.** Prima: Home e Fine non funzionavano. Ora: funzionano Home, Fine, Ctrl+Home, Ctrl+Fine, Ctrl+Freccia sinistra e destra (salto di parola), Ctrl+Backspace e Ctrl+Canc (cancellano una parola), Ctrl+A, Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+Ins, Maiusc+Ins e Maiusc+Canc; con Maiusc la selezione si estende.
- **Pagina su e Pagina giù.** Prima: non spostavano la selezione. Ora: nell'elenco di Changes e nel Log spostano di una pagina di righe.

## 0.9.1 (2026-12-11)

Contenuti: link e commento sul work item, correzioni del Log e della working copy.

Installazione: sostituisce la 0.9.0. Pre-release per il collaudo. Il file scaricato ora si chiama `SVNAssist-<versione>.vsix`.

### Novità

- **Link e Commento sul work item.** Prima: il link si decideva da una casella e dalle opzioni. Ora: accanto a **Commit** ci sono le caselle **Link** e **Commento**, sempre presenti con un work item nel messaggio e senza configurazione; partono spuntate solo se lo stato del work item risulta risolto o chiuso. Si scrive dopo il cambio di stato, e solo se è riuscito.
- **Testo del commento.** Prima: autore e messaggio di commit. Ora: “Specifica risolta dalla revisione rN del ramo X.” (con il tipo del work item), al posto del commento precedente di SVNAssist.
- **Un solo link a revisione.** Prima: restavano i link a revisioni aggiunti a mano. Ora: ogni link a una revisione dello stesso repository viene sostituito; gli altri link restano.
- **Applica ora.** Accanto alla tendina dello stato del work item, un pulsante porta il work item allo stato scelto subito, senza fare un commit.

### Correzioni

- **Il proprio commit non è più “da scaricare”.** Prima: riaprendo Visual Studio la working copy risultava indietro. Ora: conta quello che la working copy ha davvero.
- **Stato del work item nel Log.** Prima: il testo si sovrapponeva. Ora: corretto.
- **Revisione attuale nel Log.** Prima: era segnata anche con la scritta “sei qui”. Ora: restano la barra e il numero evidenziato.
- **Tendina degli stati del work item.** Prima: mancava quando l'intestazione era già nel messaggio (messaggio conservato o recente) e per i tipi con elenco vuoto, come “Specifica”. Ora: compare sempre; per quei tipi si legge la scheda del tipo.
- **Tendina del work item.** Prima: copriva il contenuto sotto. Ora: lo sposta.

## 0.9.0 (2026-12-01)

Contenuti: rinomina e spostamento con la cronologia, file cambiato sul server, barre di modifica nell'editor, pannello più compatto.

Installazione: sostituisce la 0.8.1. Pre-release per il collaudo.

### Novità

- **Rinomina e spostamento con la cronologia.** Rinominando o spostando in Visual Studio un file o una cartella versionati, SVNAssist registra l'operazione con SVN: **Show Log** e blame del nuovo nome conservano la storia.
  - Se un documento coinvolto ha modifiche non salvate, o è in corso un'altra operazione, non viene registrato nulla: in **SVN Changes** si selezionano l'elemento mancante e quello nuovo e si usa **Ripara spostamento**.
  - **Ripara spostamento** vale anche per le rinomine fatte fuori da Visual Studio e non ancora committate.
  - Dopo lo spostamento di una cartella il commit può richiedere prima **SVN Update**.
- **File cambiato anche sul server.** In **SVN Changes** un segno indica i file modificati in locale che hanno una versione più recente sul server. Si aggiorna con il controllo periodico delle nuove revisioni; con la modalità leggera è spento.
- **Barre di modifica nell'editor.** A sinistra del testo: verde per le righe aggiunte, blu per le modificate, un triangolo rosso per quelle cancellate, rispetto alla versione BASE.
  - Click su una barra mostra le righe precedenti; tasto destro > **Annulla questa modifica (riporta a BASE)**.
  - Compaiono quando SVNAssist è già attivo; sono spente in modalità leggera e sui file molto grandi.

### Modifiche

- **Barra del pannello su una riga.** Il pulsante **Merge** non è più in alto: **SVN Merge…** è nel menu **⋯**.
- **Conflitti compatti.** Ogni conflitto occupa una riga con **Apri editor di merge** e **Segna come risolto**; **Risolvi come** e i file di appoggio si vedono aprendo la riga.
- **Menu ⋯.** Comandi raggruppati in **SVN**, **Vista** e **Configura**. Il tema si sceglie in **Tools > Options > SVNAssist**.
- **Tab.** Le tab compaiono solo con Azure DevOps attivo.
- **Filtri del Log.** Si aprono con il pulsante **Filtri** e restano visibili quando un filtro è attivo.

## 0.8.1 (2026-11-30)

Contenuti: operazioni annullabili, blame e Show Log delle righe, correzioni di Azure DevOps.

Installazione: sostituisce la 0.8.0.

### Modifiche

- **Show Log delle righe: catena dei merge.** Prima: sotto il merge che aveva toccato le righe comparivano le revisioni unite. Ora: se l'ultima modifica è un merge, si risale a catena fino alla prima revisione che ha modificato la riga senza essere un merge, già selezionata con il suo diff; se la riga è stata scritta nel merge stesso o l'origine non viene trovata, il messaggio lo dice.
  - Il pulsante **Mostra tutta la storia** cerca tutte le revisioni delle righe; sui file grandi può richiedere minuti e si interrompe con **Annulla ricerca**.
  - Il filtro del Log non si applica allo Show Log delle righe.
- **Who Changed This Line.** Prima: si apriva una finestra con il risultato. Ora: **SVN: Who Changed This Line** accende il blame nell'editor.
- **Collegamento dei rami Azure DevOps.** Prima: i collegamenti stavano tutti nel file `.svnassist`. Ora: ogni ramo ha il proprio file nascosto `.svnassist-…`; il vecchio file viene ancora letto.
  - Dopo un rientro il ramo di destinazione contiene anche i file dei rami uniti.
- **Merge parziale.** La voce di menu **SVN Merge parziale…** non c'è più: la cartella si sceglie con **Solo una cartella…** nel selettore di **SVN Merge**.
- **Tab Azure.** Compare solo con l'integrazione attiva; si configura da **Collega Azure DevOps…**.

### Correzioni

- **Collega la revisione.** Prima: il link alla revisione veniva aggiunto anche togliendo la spunta. Ora: la scelta viene rispettata.
- **Work item nei messaggi di merge.** Prima: ogni link a un work item nel testo del commit riceveva link, commento e stato. Ora: valgono solo i work item nell'intestazione in cima al messaggio; un link incollato senza la riga del titolo sopra non collega.
- **Stato dopo il commit.** Prima: lo stato scelto veniva applicato a tutti i work item del messaggio. Ora: solo all'ultimo collegato, quello per cui è stato scelto.
- **Conflitto sul file dei collegamenti.** Prima: il rientro di un secondo ramo poteva dare un conflitto sul file nascosto. Ora: i rami scrivono file diversi.
- **Azure lento o non raggiungibile.** Prima: il Log restava in caricamento anche per minuti. Ora: il Log compare subito le richieste ad Azure DevOps scadono dopo 15 secondi e l'accesso con Azure CLI dopo 60 al massimo.
- **Azure: testo e scelte.** Prima: potevano andare persi il testo scritto durante la ricerca e il token digitato, il tasto Invio poteva scegliere un suggerimento superato, **Prepara la chiusura** poteva riaprire un work item chiuso e le richieste di accesso si ripetevano. Ora: corretto.
- **Blame annullabile.** Prima: spegnendo il blame o chiudendo l'editor la ricerca continuava, e ogni riga attraversata dal cursore ne avviava un'altra. Ora: si ferma, e l'autore originale viene cercato solo quando il cursore resta sulla riga.
- **Blame e Show Log: attese ripetute.** Prima: il Log ricalcolava il blame già fatto nell'editor e per righe non committate leggeva tutta la storia del file. Ora: il blame viene riusato e per le righe non committate la risposta è immediata.
- **Blame con modifiche non salvate.** Prima: poteva mostrare l'autore di un'altra riga. Ora: segue le righe salvate, segnala le righe modificate e si aggiorna quando il file cambia su disco. Accendendo il blame (anche con **SVN: Who Changed This Line**) o aprendo il Log dal blame, un file con modifiche non salvate può essere salvato.
- **Annulla nelle operazioni lunghe.** Prima: commit, creazione di branch o tag, preparazione e anteprima del merge e caricamento del Log non si potevano interrompere, e **Annulla** in **Branch/Tag** chiudeva la finestra mentre la copia proseguiva. Ora: si interrompono; per commit e copie interrotti dopo l'invio viene chiesto di controllare nel Log.
- **Update annullato.** Prima: annullando durante il conteggio partiva un cleanup, e l'Update avviato dal Log non mostrava **Annulla** nel Log. Ora: corretto.
- **Messaggi di stato.** Prima: annullamenti e avvisi comparivano come successi e sparivano dopo pochi secondi. Ora: restano, con il relativo pulsante.
- **Lingua dal menu.** Prima: la scelta tornava indietro. Ora: resta.
- **Chiavi e token.** Prima: una chiave API o un token salvati non si potevano cancellare. Ora: **Cancella chiave** e **Cancella token** nelle procedure guidate.
- **Rallentamenti.** Prima: i controlli dei prerequisiti ritardavano il primo elenco delle modifiche, e le opzioni potevano essere salvate di nuovo a ogni ritorno su Visual Studio. Ora: corretto.
- **Tema chiaro.** Prima: le tab e le schede Azure usavano i colori del tema scuro. Ora: seguono il tema.

## 0.8.0 (2026-11-30)

Contenuti: Show Log per le righe selezionate, blame nell'editor, Azure DevOps facoltativo, merge parziale, Update a una revisione dal Log, opzioni di Visual Studio 2026.

Installazione: sostituisce la 0.7.1. Include le modifiche della 0.7.2, non rilasciata a parte.

### Novità

- **Show Log per le righe selezionate.** Nell'editor, tasto destro su una riga o su un blocco di righe > **SVN: Show Log for Selected Lines**: si apre il **Log** sulla revisione che ha scritto per ultima quelle righe, con il diff ridotto al blocco che le contiene.
  - Se la riga è arrivata con un merge, sotto il merge compaiono le revisioni originali e il ramo di origine. La casella **Includi revisioni unite** le nasconde.
  - La ricerca mostra il passo in corso e i secondi trascorsi e si può interrompere con **Annulla ricerca**. Un nuovo Show Log annulla quello ancora in corso.
  - Se le righe selezionate non sono ancora committate, il Log lo dice.
- **Blame su richiesta nell'editor.** Il pulsante **Blame** nella barra in basso dell'editor mostra, in fondo alla riga del cursore, revisione, autore, data, ramo e messaggio dell'ultima modifica. Un altro click lo spegne.
  - Per le righe arrivate con un merge viene cercato l'autore originale.
  - Tasto destro sul blame: **Show Log di questa riga**, **Ricalcola**, **Spegni**. Tasto destro nell'editor: **SVN: Who Changed This Line**.
- **Azure DevOps (facoltativo).** Collega commit e rami ai work item. Resta spento finché non è configurato.
  - Configurazione guidata nel pannello **SVN Changes** (**Collega Azure DevOps…**) con account aziendale tramite Azure CLI, accesso Windows o token PAT. Ogni controllo non superato indica come sistemare.
  - Nel commit: casella **Work item** con elenco dei work item aperti, intestazione e link in cima al messaggio, **Stato dopo il commit**, **Collega la revisione**.
  - Un ramo si può collegare a un work item o segnare come **Ramo di rilascio**; il collegamento sta nel file nascosto `.svnassist` ed entra nel commit successivo. Quando un ramo rientra per intero, viene proposta la chiusura del suo work item.
  - Tab **Azure** nel pannello con lo stato dell'integrazione e del ramo corrente.
- **Merge parziale.** **SVN Merge parziale…** unisce solo una cartella scelta, dopo un controllo di compatibilità con il ramo di origine. La cartella si può scegliere anche dal selettore di **SVN Merge**.
- **Update a una revisione dal Log.** Tasto destro su una revisione del ramo: **Update della working copy** a quella revisione, oppure del solo file o cartella del log. Con modifiche locali viene chiesta conferma.
- **Tema della finestra Log.** La finestra **Log** può seguire le altre finestre SVNAssist oppure essere sempre chiara o scura.

### Modifiche

- **Opzioni di Visual Studio 2026.** Prima: **Tools > Options > SVNAssist** apriva una pagina in una finestra separata. Ora: le impostazioni sono nella finestra Options di Visual Studio 2026; i valori esistenti vengono riportati. Chiavi API e token si inseriscono nelle procedure guidate del pannello.
- **Visual Studio 2022 non più supportato.** Serve Visual Studio 2026 (18.x).
- **Lettura del Log.** La revisione a cui si trova la working copy è indicata con **sei qui**. Messaggio ed elenco dei file sono più leggibili, **Solo percorsi interessati** resta visibile durante lo scorrimento e **Diff a tutto schermo** allarga il diff.

### Correzioni

- **Regole di commit nel profilo utente.** Prima: **Genera con AI** leggeva le regole personali solo da `%USERPROFILE%\.copilot\copilot-instructions.md`. Ora: legge anche `%USERPROFILE%\copilot-instructions.md`, il file usato da Visual Studio 2026; lo stesso testo in entrambi i file viene usato una volta sola.
- **Totale dell'avanzamento di Update.** Prima: il totale poteva contare anche i file appena committati. Ora: conta solo le novità presenti sul server.

## 0.7.1 (2026-11-24)

Contenuti: Gemini mai in Automatico, aggiornamento automatico che segue solo svn:ignore, editor di merge che non chiude il conflitto da solo, righe oltre le prime 300 preparate solo a richiesta.

Installazione: sostituisce la 0.7.0.

### Modifiche

- **Gemini solo se scelto.** Prima: con **Provider AI per i commit message** su `Automatico`, Gemini entrava nella sequenza se trovava una chiave Gemini o le variabili `GEMINI_API_KEY` / `GOOGLE_API_KEY`. Ora: in `Automatico` Gemini non viene mai usato; si usa solo scegliendolo come provider. Torna la regola della 0.6.0.
- **Righe oltre le prime 300 preparate solo a richiesta.** Con più di 300 righe in una sezione di **SVN Changes**, SVNAssist prepara solo le prime 300 finché non premi **Mostra tutti (N nascosti)…** o scrivi nel campo **Filtra i file…**; il filtro cerca sempre fra tutti i file.

### Correzioni

- **Modifiche nelle cartelle Debug, Release, x64, x86, packages e artifacts.** Prima: le modifiche ai file versionati in queste cartelle (e ai file `.log`, `.user`, `.tmp`, `.cache`) non aggiornavano **SVN Changes** in automatico. Ora: vengono rilevate. L'aggiornamento automatico salta solo le cartelle che svn ignora (`svn:ignore`, `svn:global-ignores`, `global-ignores` della configurazione di svn) e la cartella `.svn`.
  - Anche `bin`, `obj` e `.vs` non sono più saltate d'ufficio: se non sono in `svn:ignore`, una compilazione fuori da Visual Studio aggiorna **SVN Changes**. Per evitarlo aggiungile a `svn:ignore`.
- **Editor di merge: il conflitto non si chiude più da solo.** Prima: chiudendo l'editor di merge di Visual Studio dopo aver salvato un file senza marcatori di conflitto, il conflitto veniva segnato come risolto, anche con un merge salvato a metà. Ora: un messaggio dice cosa resta da fare e il conflitto si chiude solo con **Segna come risolto**.

## 0.7.0 (2026-11-23)

Contenuti: Modalità leggera per PC poco potenti e pausa automatica in compilazione, limite iniziale a 300 righe per sezione, Testa chiave in Options, badge provider AI, percorso working copy apribile con click, Merge nell'intestazione di Changes, menu Risolvi come sui conflitti, azioni inline su Shelved, editor di merge isolato per istanza VS.

Installazione: sostituisce la 0.6.1. Provata su Visual Studio 18 (2026). Visual Studio 2022 (17.x) è dichiarato come supportata ma non provata.

### Novità

- **Modalità leggera (PC poco potenti).** Nuova opzione in `Tools > Options > SVNAssist > Generale`, spenta di default: disattiva il watcher continuo su disco e il controllo periodico delle revisioni sul server.
  - Con l'opzione attiva lo stato si aggiorna quando salvi un file in Visual Studio, quando la finestra di Visual Studio torna in primo piano (con intervallo minimo di 5 secondi) e alla pressione di Refresh.
- **Testa chiave in Tools > Options.** Accanto alla chiave API di Claude API, OpenAI-compatibile / GitHub Models e Gemini compare il pulsante **Testa chiave**.
  - Un click salva l'eventuale chiave incollata (cifrata per il tuo utente Windows), interroga il provider scelto e mostra sotto la riga il numero di modelli disponibili oppure l'errore restituito.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/it/05-options-070.png" width="720" alt="Schermata Options con Testa chiave per Gemini e opzione Modalità leggera">

  *Le impostazioni Provider collegato con Testa chiave e Generale con Modalità leggera (PC poco potenti).*
- **Provider AI attivo nella barra di commit.** Accanto a **Genera con AI** compare il nome del provider e del modello in uso (oppure `Auto`). Un click apre la procedura guidata per cambiare provider o modello.
- **Percorso della working copy in SVN Changes.** Sotto l'intestazione compare il percorso della working copy corrente. Un click apre il campo di testo per cambiare cartella; `Esc` chiude il campo senza aprire il menu **Altre azioni**.
- **Pulsante Merge nell'intestazione di Changes.** Il comando **Merge** compare direttamente accanto al selettore del branch nell'intestazione di SVN Changes, in aggiunta alla voce in **Altre azioni**.

### Modifiche

- **Riquadro Conflitti con menu Risolvi come.** Su ogni conflitto di testo restano visibili **Apri editor di merge** e **Segna come risolto**; **Usa la mia**, **Usa la loro**, **Usa entrambe (mia poi loro)** e **Usa entrambe (loro poi mia)** passano nel menu **Risolvi come**. Con 2 o più conflitti di testo, le azioni globali si raccolgono nell'unico menu **Risolvi tutti come**.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/it/01-changes-070.png" width="480" alt="Pannello SVN Changes con Merge nell'intestazione, percorso WC, etichetta AI e Conflitti">

  *Il pannello SVN Changes con il pulsante Merge, il percorso della working copy, il badge AI e il riquadro Conflitti.*

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/it/02-conflitti-menu.png" width="480" alt="Menu Risolvi come con le quattro strategie di risoluzione">

  *Il menu Risolvi come con le quattro opzioni di risoluzione per file.*
- **Azioni dirette sugli Shelved.** Ogni riga della sezione **Shelved (n)** mostra le icone dirette per **Unshelve** e **Elimina**, oltre al menu completo del tasto destro.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/it/03-shelved-inline.png" width="480" alt="Sezione Shelved espansa con pulsanti diretti Unshelve ed Elimina">

  *La sezione Shelved (1) espansa con i pulsanti diretti per applicare ed eliminare lo shelve.*
- **Testata della vista Merge nel Log.** Titolo, conteggio delle revisioni e i pulsanti **Anteprima**, **Merge tutto**, **Merge selezionate (n)** e **Deseleziona** sono disposti affiancati nella fascia superiore della vista Merge.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/it/04-merge-compatto.png" width="720" alt="Vista Merge nel Log con testata e pulsanti affiancati">

  *La testata della vista Merge nel Log con titolo, descrizione e pulsanti nella fascia superiore.*
- **Riduzione del carico su solution grandi e durante la compilazione.**
  - Le sezioni **Staged**, **Modifiche** e **Non versionati** mostrano inizialmente 300 righe per sezione, con il pulsante **Mostra tutti (N nascosti)…** per espandere l'elenco completo.
  - L'aggiornamento automatico va in pausa durante la compilazione e il caricamento della solution, allunga l'attesa dopo raffiche di scritture su disco (da `1,5 s` a `10 s`) ed esclude cartelle di pacchetti NuGet (`packages`), risultati test (`TestResults`) e file temporanei di compilazione.
  - Le finestre di SVNAssist non visibili vengono messe in pausa dopo 5 secondi; i glifi in Solution Explorer si aggiornano a blocchi di 8 progetti e solo quando cambia lo stato.
  - Il controllo periodico dei lock di altri utenti sul server non interroga il server se non ci sono file versionati modificati.
- **Gemini in Automatico quando è impostata una chiave.** Quando **Provider AI per i commit message** è impostato su `Automatico`, Gemini entra nella sequenza dopo Copilot, Claude Code, Claude API e OpenAI-compatibile se trova una chiave configurata o nelle variabili d'ambiente; modello predefinito `gemini-2.5-flash`.

### Correzioni

- **Editor di merge con più istanze di Visual Studio aperte.** Prima: aprendo il merge di un conflitto da `SVN Changes` con due o più finestre di Visual Studio aperte, la vista di merge poteva aprirsi nell'altra finestra senza registrare le modifiche. Ora: quando non si usa TortoiseMerge, l'editor di merge si apre nella stessa istanza di Visual Studio e rileva lo stato al salvataggio e alla chiusura.
- **Errore all'avvio sulle scorciatoie del diff.** Prima: all'avvio di Visual Studio il log poteva riportare un errore di argomento non valido su `Alt+F8` e `Shift+Alt+F8`. Ora: il controllo riconosce le scorciatoie già assegnate anche con nomi localizzati e azzera l'errore di avvio.
- **Annulla riga nel diff vicino all'ultima riga.** Prima: annullando l'ultimo blocco di un diff a fine file il comando poteva andare fuori dai limiti delle righe. Ora: l'intervallo di righe viene verificato prima di applicare l'annullamento.
- **File esterni alla working copy e risorse temporanee.** Prima: aprire o controllare file fuori dalla working copy ripeteva le verifiche e alla chiusura potevano restare cartelle temporanee o letture bloccate. Ora: le radici esterne vengono memorizzate e le cartelle temporanee vengono eliminate alla chiusura.

## 0.6.1 (2026-11-18)

Contenuti: Options con l'interfaccia moderna, riassunto delle revisioni in arrivo basato sulle modifiche vere, crediti AI di Copilot. Si installa sopra la 0.6.0.

Installazione: come la 0.2.0.

### Modifiche

- **Options con l'interfaccia moderna.** Tools > Options > SVNAssist (e il link **General** del nuovo Settings di Visual Studio) mostra la stessa interfaccia di Changes e Log, in schede: Commit message AI, Modelli e chiavi, Generale, Scorciatoie. Le modifiche si applicano subito, anche le API key (cifrate, mai riletta nella pagina). Non è ancora la registrazione nativa nel Settings: la scritta "not migrated yet" del Settings resta.
- **Il riassunto delle revisioni in arrivo spiega cosa è entrato.** Prima: diceva che erano stati modificati dei file. Ora: legge le modifiche vere di ogni revisione (`svn diff`) e dice, con il nome dell'autore, cosa cambia nel comportamento del codice, per esempio "Andrea ha tolto il collo di bottiglia dalla coda dei messaggi". Niente più elenchi di file. Con molte revisioni il riassunto dice su quante si basa.
  - All'AI vanno ora messaggi di log e modifiche (diff) delle revisioni; dei file sensibili (`.env`, chiavi, certificati) solo il nome. Il testo sotto il riassunto e la descrizione dell'opzione lo dicono.
- **Crediti AI di GitHub Copilot.** Con **Mostra modello e costo nel messaggio generato** la riga di stato di Copilot dice modello, token e crediti AI spesi (quelli che vedi su GitHub), per esempio "gpt-6-luna · 1.200 token in / 300 out · 0,25 crediti AI". Se Copilot non li dichiara non si scrive nulla, mai zero; se li dichiara solo per alcune chiamate si scrive "≥ … (parziale)".

### Correzioni

- **Le scelte di Options non tornano ad Automatico.** Prima: cambiando la lingua dell'interfaccia dopo aver salvato, provider, lingua dei commit e tema potevano tornare ad Automatico. Ora: la scelta resta.

## 0.6.0 (2026-11-18)

Contenuti: spiegazione AI delle revisioni in arrivo prima di SVN Update (opzione), modello e consumo dell'AI in una riga leggibile, Gemini come provider AI, Apri file di questa revisione nell'editor, Copia percorso nel repository, conferma sul pulsante Annulla del diff.

Installazione: come la 0.2.0.

### Novità

- **Spiegazione delle revisioni in arrivo prima di SVN Update.** Con l'opzione **Spiega le revisioni in arrivo prima di SVN Update** (Tools > Options > Commit message AI, spenta di default) SVN Update mostra prima le revisioni che stanno per entrare: autore, data, messaggio e file toccati (A/M/D). Poi puoi scegliere **Update now** o **Cancel**.
  - Il pulsante **Genera riassunto AI** (poi **Rigenera**) chiede all'AI di spiegare a parole semplici cosa cambia e quali sono i rischi. Parte solo con il click: se non lo premi, l'AI non viene mai chiamata.
  - Il riassunto usa la lingua dei commit message scelta in Changes.
  - Sotto il riassunto si vede il modello usato (quello dei commit) e quanto ha consumato.
  - All'AI vanno solo messaggi di log e nomi dei file, mai il contenuto. Con molte revisioni il riassunto dice su quante si basa.
  - **Update now** e **Cancel** restano attivi anche mentre il riassunto è in preparazione e lo interrompono.
  - Con l'opzione spenta SVN Update parte subito come prima. Vale per il comando di Changes, non per Update da Solution Explorer né per il merge.
- **Gemini come provider AI.** Si sceglie nella procedura guidata e in Tools > Options, con la chiave di Google AI Studio. L'elenco dei modelli viene da Google. Con "Automatico" non viene scelto da solo, così la chiave condivisa non va a Google per errore.
- **Apri file di questa revisione nell'editor.** Nel Log, dal menu della revisione (se tocca un solo file) o dal tasto destro sulla riga file, apre il file com'era in quella revisione, in sola lettura e con i colori del linguaggio. Se il file è cancellato apre la versione precedente. I file binari non si aprono e lo dice un messaggio.
- **Copia percorso nel repository.** Nel menu del Log copia `percorso@rN` dei file della revisione, uno per riga.

### Modifiche

- **Modello e consumo dell'AI in una riga leggibile.** Con **Mostra modello e costo nel messaggio generato** la riga di stato dice per esempio "Sonnet 5.5 · 1.240 token in / 310 out · ≈ 0,04 $". Con Claude Code si vedono anche il costo, con Claude API e OpenAI-compatibile solo i token.
- **Annulla nel diff chiede conferma.** Il pulsante Annulla accanto a un blocco del diff chiede conferma prima di riportare il blocco alla versione BASE.
- **Avvisi di sicurezza di MessagePack risolti.** Il backend usa una versione aggiornata.

## 0.5.0 (2026-11-18)

Contenuti: Branch/Tag, Create Patch, Apply Patch, Shelve, controlli sul server al commit, lock di altri utenti, risoluzione dei conflitti per gruppo, elenco dei modelli AI dal provider, accesso AI da rifare con un pulsante, modello e costo nel messaggio generato (opzione), Merge da cartella, Merge applicato una revisione alla volta.

Installazione: come la 0.2.0. Provata su Visual Studio 18 (2026). Visual Studio 2022 (17.x) è dichiarata come supportata ma non provata.

### Novità

- **SVN Branch/Tag...** Crea un branch o un tag sul server a partire da HEAD del ramo corrente, da una revisione o dalla working copy (con le modifiche locali). Si apre dal menu SVNAssist, da "Altre azioni" in Changes e dal selettore di Switch.
  - Il messaggio di log è precompilato.
  - L'opzione **Passa subito al nuovo branch** esegue lo switch dopo la creazione.
  - Il nome viene controllato. Se esiste già, compare un errore e il dialogo resta aperto.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/it/01-branch-tag.png" width="560" alt="Dialogo SVN Branch/Tag">

  *Il dialogo SVN Branch/Tag.*
- **Layout del repository rilevato da solo.** Se l'URL non corrisponde al layout impostato nelle Options, SVNAssist riconosce le cartelle trunk/main, branches/branch e tags/tag. Il layout rilevato è usato da Switch, Merge, Branch/Tag e dall'etichetta del ramo.
- **Create Patch... e Apply Patch...**
  - Create Patch salva le modifiche di una sezione, di un file o di una selezione in un file .patch. Include anche i file non versionati, come file nuovi. Binari e file vuoti non entrano nella patch e vengono segnalati.
  - Apply Patch mostra un'anteprima con i file toccati, i rifiuti e i conflitti, e applica la patch dopo la conferma.
  - Le patch usano percorsi relativi e si applicano anche su un'altra working copy.
- **Shelve... / Unshelve.** Mette da parte le modifiche, come git stash.
  - Chiede un nome e l'opzione **Tieni le modifiche nella working copy**.
  - La sezione **Shelved (n)** in Changes elenca i salvataggi. Il menu ha Unshelve, Applica e tieni, Salva come .patch ed Elimina.
  - Binari e file vuoti restano dove sono; l'avviso prima di procedere indica per ogni file il motivo: (vuoto), (binario) o (aperto da un altro programma).

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/it/02-shelve.png" width="560" alt="Dialogo Shelve">

  *Il dialogo Shelve, aperto dal menu del tasto destro su un file.*
- **Backup prima dei revert di massa.** Prima di Revert di tutto e di Annulla merge, le modifiche locali vengono salvate in una cartella nascosta della working copy, che non compare tra i non versionati.
  - Dopo l'operazione il pulsante **Ripristina modifiche** le riapplica.
  - Il backup viene eliminato dopo il ripristino o alla prossima operazione. I backup oltre 7 giorni o 200 MB vengono eliminati all'avvio.
  - Se manca spazio su disco, SVNAssist chiede se procedere senza backup.
- **Controllo del server al commit.** Prima del commit SVNAssist verifica se sul ramo ci sono revisioni di altri utenti. In quel caso avvisa che la working copy non le contiene e propone SVN Update. Se il commit avviene comunque, dopo il commit compaiono un avviso e il pulsante **SVN Update ora**; l'indicatore della revisione resta arancione.
- **Avviso sui marcatori di conflitto.** Al commit, se un file contiene marcatori di conflitto (anche rientrati), compare un avviso con la richiesta di conferma.
- **Lock di altri utenti.** In Changes un lucchetto con "Bloccato da <utente>" indica i file bloccati da altri; il tooltip riporta data e commento. Si aggiorna con il controllo periodico delle nuove revisioni.
- **Usa la mia per tutti / Usa la loro per tutti.** Risolvono insieme i conflitti di testo, con conferma e elenco dei file. Conflitti ad albero e di proprietà sono esclusi.
- **Usa entrambe.** Nella risoluzione di un conflitto di testo, unisce le due versioni: la mia seguita dalla loro, oppure la loro seguita dalla mia. Disponibile anche per tutti i conflitti.
- **Segna come risolto sul file aperto.** Quando in Visual Studio è aperto un file in conflitto, una barra sopra il documento offre Segna come risolto, Usa la mia, Usa la loro, Usa entrambe e Apri editor di merge.
- **Menu del tasto destro.** Nel riquadro Conflitti di Changes e nel Log il tasto destro sulle righe selezionate apre un menu di azioni (anche con Maiusc+F10 o il tasto Menu). Nei conflitti include Apri file e Copia percorso. Nel menu di riga di Changes c'è anche l'apertura del file in Esplora file.
- **Modelli AI dal provider.** La scelta del modello mostra l'elenco restituito dal provider, senza voci "consigliato".
  - **Aggiorna elenco** rilegge l'elenco; altrimenti viene riletto dopo 24 ore.
  - **Altro...** permette di scrivere il nome di un modello non in elenco.
  - L'elenco viene sempre dal provider collegato: SVNAssist non ha elenchi di modelli propri. Se il provider non è collegato o non risponde, al posto della tendina compare "Non collegato" con l'invito a collegarlo. Con Claude Code (abbonamento) l'elenco richiede una API key Anthropic. In Tools > Options il modello è un campo di testo.
  - Con GitHub Copilot sono indicati il costo stimato per commit (moltiplicatore premium), il modello predefinito, il modello usato e l'account collegato.
  - Se il modello non risponde, l'errore riporta il motivo del provider e propone un'azione.
  - **Rifai l'accesso.** Se la generazione fallisce perché l'accesso al provider è scaduto o mancante (sessione scaduta, non collegato, chiave non valida), accanto all'errore compare il pulsante **Rifai l'accesso**. Apre la procedura sul passo Accesso: con GitHub Copilot e Claude Code lancia subito il login in un terminale, con una API key permette di incollarne una nuova. Alla fine, Fine rigenera il messaggio.
  - **Mostra modello e costo nel messaggio generato.** Opzione in Tools > Options > SVNAssist > Commit message AI, spenta di default. Se attiva, la riga di stato dopo Genera con AI scrive il modello usato e il costo dichiarato dal provider (con GitHub Copilot, le richieste premium). Se il provider non dichiara un costo valido compare "costo non disponibile": SVNAssist non stima mai un costo. Con l'opzione spenta, con Copilot compare solo il modello usato.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/it/03-modelli-ai.png" width="560" alt="Passo Model della procedura AI">

  *Il passo Model della procedura guidata: l'elenco viene dal provider.*
- **Merge da una cartella.** SVN Merge... da una cartella di Solution Explorer lavora solo su quel sottoalbero. Un verdetto indica se la cartella è Compatibile con il merge o se il merge non è possibile.
- **File di ogni revisione.** Nella selezione delle revisioni da unire, sotto la tabella compare l'elenco dei file coinvolti (A, M, D). Un click su un file apre il diff di quella revisione.
- **Anteprima del merge per revisione.** L'anteprima è raggruppata per revisione, con i file di ciascuna. I file con un conflitto previsto sono indicati con una C rossa e dal numero di possibili conflitti.
- **Show Log: percorsi modificati.** Per la revisione scelta, il Log elenca i percorsi modificati con i conteggi per azione. L'opzione **Solo percorsi interessati** nasconde i percorsi fuori dal file o dalla cartella da cui è stato aperto il Log.
- **Merge con modifiche pendenti.** Il merge non è più bloccato da modifiche non committate. Compare un avviso con il numero di elementi modificati e i file in comune con il merge. Prima del merge le modifiche vengono copiate in una cartella di sicurezza. Annulla merge ripristina le modifiche pendenti oltre ad annullare il merge. Dopo il commit del merge la copia viene eliminata.
- **Merge applicato una revisione alla volta.** Il merge procede con l'avanzamento "revisione N di TOT (rNNNNN)". Se una revisione va in conflitto, il merge si ferma.
  - Il messaggio indica cosa è stato applicato, cosa manca e cosa fare: risolvere i conflitti, segnarli come risolti, scegliere Continua merge. Non serve rifare il merge.
  - **Continua merge** applica solo le revisioni rimaste.
  - Lo stato è salvato su disco: il merge si può riprendere dopo il riavvio di Visual Studio.
  - Il banner "Merge interrotto" in Changes e nel Log mostra applicate, rimaste e passi da fare, con i pulsanti Continua merge, Annulla merge e Scarta stato.
- **Avanzamento con percentuale.** Switch, Update e Update to revision mostrano una barra con percentuale e "N di circa M elementi" quando il totale si ricava (massimo 10 secondi di attesa). Altrimenti resta la barra indeterminata.
- **Update to revision con finestra di avanzamento** e pulsante Annulla.
- **Stato più completo.** Changes riconosce conflitti di proprietà, elementi ostruiti, elementi incompleti e tree conflict.
- **Limiti dell'AI per provider.** La lunghezza del diff inviato e quella della risposta dipendono dal provider, invece di un unico limite applicato a tutti.

### Modifiche

- **Update to revision.** L'elenco mostra solo le revisioni del ramo corrente.
- **Segna come risolto.** Se il file è uguale alla versione di base (per esempio perché la scelta è stata tolta nell'editor di merge), SVNAssist avvisa prima di procedere.
- **Merge.** Le revisioni vengono lette senza l'elenco dei file, in parallelo e memorizzate. I tempi di ogni fase vengono scritti nel log di SVNAssist. L'efficacia sul tempo di merge non è stata misurata.

### Correzioni

- **Recenti.** Prima: cliccando una voce in Recent il testo non veniva selezionato né scritto; compariva dopo aver premuto un altro pulsante. Ora: il testo scelto compare subito nel campo.
- **Avanzamento del merge.** Prima: compariva due volte, nella finestra Changes e nella scheda Log. Ora: la finestra completa si vede solo nella vista da cui parte l'operazione; nell'altra compare una striscia che non blocca.
- **Avanzamento da fermo.** Prima: la finestra di avanzamento mostrava "0 elementi" prima dell'inizio. Ora: mostra un testo che indica l'attesa.
- **Merge fermato da un conflitto.** Prima: l'errore compariva più volte e Changes non si aggiornava. Ora: Changes mostra la sezione Conflitti e compare un solo messaggio.
- **Update to revision.** Prima: scegliendo una revisione precedente alla creazione del ramo si otteneva un errore. Ora: l'elenco contiene solo le revisioni del ramo.
- **Create Patch con file aperti da altri programmi.** Prima: se tra i non versionati selezionati c'era un file aperto in esclusiva (per esempio nella cartella .vs di Visual Studio), la patch non veniva creata ("Il processo non può accedere al file"). Ora: la cartella .vs non entra nella patch e un file aperto da un altro programma viene segnalato tra quelli esclusi.
- **Avviso di conflitti dopo il merge.** Prima: dopo aver risolto i conflitti in Changes, il risultato del merge continuava a mostrare "N in conflitto". Ora: il numero segue lo stato reale della working copy e l'avviso sparisce quando non restano conflitti.
- **Login dal terminale.** Prima: il terminale aperto da Accedi (per esempio per Claude Code) si chiudeva subito. Ora: resta aperto.

## 0.4.0 (2026-11-15)

Contenuti: Solution Explorer (icone di stato, SVN Add, Show Log), opzioni di Show Log, selezione multipla in Changes, Cleanup con opzioni, finestra di avanzamento con Annulla, recupero dello switch interrotto. Include le modifiche della 0.3.2, che non è stata rilasciata a parte.

Installazione: come la 0.2.0.

### Novità

- **Selezione multipla in Changes.** Ctrl+click aggiunge o toglie un elemento, Maiusc+click seleziona un intervallo (anche tra sezioni). Da tastiera: Maiusc+frecce, Ctrl+Spazio, Ctrl+A. Il tasto destro mostra le azioni valide per tutta la selezione, con il conteggio. Spazio e Canc valgono per tutti gli elementi selezionati.
- **Canc sulle cartelle.** Una cartella versionata viene eliminata con svn delete (resta da committare); una non versionata va nel cestino. La conferma elenca gli elementi.
- **AI: Più corto e Più dettagliato.** Il menu del messaggio di commit ha queste due voci oltre a Genera.
- **Show Log: Stop on copy/rename.** L'opzione è spenta di default: il Log mostra la storia completa oltre le copie e le rinomine.
- **Show Log: Include merged revisions.** Le revisioni entrate per merge sono annidate sotto il merge; un merge inverso è segnalato.
- **Show Log: diff dei file di una revisione.** Un click su un file di una revisione apre il diff di quella revisione, anche per le revisioni unite. Le opzioni si cambiano mentre il Log è aperto e il Log si ricarica.
- **Icone di stato SVN in Solution Explorer.** Normale, modificato, aggiunto, non versionato, conflitto, eliminato. Sono attive di default e si disattivano da Options. SVNAssist si registra come provider di source control solo per le soluzioni dentro una working copy SVN.
- **Menu di Solution Explorer.**
  - **Show Log** per file, progetto e cartella.
  - **SVN Add** per gli elementi non versionati, anche con selezione multipla.
  - **Check for Modifications** per i file modificati: apre il diff di Visual Studio rispetto a BASE.
- **Avviso prima dello Switch.** Se la working copy ha modifiche, compare un avviso con i conteggi per tipo e tre scelte: Continua comunque, Apri Cleanup, Annulla.
- **Cleanup con opzioni.** Da ogni punto di avvio: Break locks, Fix timestamps, Vacuum pristines, Include externals. Le opzioni distruttive (Delete unversioned, Delete ignored, Revert) sono in rosso e chiedono conferma.
  - Delete unversioned e Delete ignored saltano sempre la cartella .vs e i file tenuti aperti da Visual Studio o dal debug. Il riepilogo indica "Eliminati N, saltati M perché in uso".
  - Con svn precedente alla 1.9 le opzioni oltre il cleanup semplice sono disabilitate.
- **Finestra di avanzamento** per Switch, Update e Merge. Mostra la fase corrente, le righe di svn in sequenza e i conflitti evidenziati. Il riepilogo finale ha il pulsante **Apri i conflitti**. L'avanzamento non ha percentuale: barra indeterminata e contatore.
- **Annulla in Switch, Update e Merge.**
  - Switch o update annullato: esegue un cleanup, avvisa che la working copy può essere a metà e offre Cleanup..., Completa switch o Torna a prima dello switch (per l'update, Riprova update).
  - Merge annullato: offre il revert delle modifiche del merge (con conferma) oppure Lascia così.
- **Torna a prima dello switch.** Ripristina l'URL e la revisione di partenza, salvati prima dello switch. Le modifiche locali restano.
- **Prerequisiti senza riavvio del PC.** Dopo l'installazione di svn, .NET o degli strumenti AI da riga di comando, SVNAssist rilegge il PATH aggiornato. Se un programma è presente ma non parte, il messaggio chiede di riavviare Visual Studio.

### Modifiche

- **Cartella .vs.** Resta tra i non versionati, per poterla ignorare, ma non rende modificata la working copy. Commit All e l'avviso dello Switch non la considerano.
- **Commit All con file nuovi.** Se ci sono file non versionati, chiede "Aggiungerli al commit?" con le scelte: Sì, aggiungi e committa; No, solo i versionati; Annulla. La domanda compare anche quando ci sono solo file nuovi. Commit Staged non cambia.
- **Show Log.** L'elenco parte da HEAD, come TortoiseSVN.
- **Errori dello switch.** Gli errori su più righe si mostrano per intero e si possono copiare.

### Correzioni

- **Show Log dopo un commit.** Prima: il commit appena fatto non compariva senza un update. Ora: compare subito.
- **"Switch incompleto".** Prima: la voce restava anche quando la working copy era coerente. Ora: viene tolta da sola se l'URL è quello di partenza o di destinazione e non ci sono cartelle switched o incomplete né lock.
- **Switch interrotto da E155009** (inclusa dalla 0.3.2). Prima: svn si fermava a metà quando una cartella era tenuta aperta (da Visual Studio, dal designer o da un antivirus); l'errore compariva su una riga troncata, l'intestazione mostrava il ramo vecchio, il selettore segnava il nuovo come "(corrente)" e rifiutava di rifare lo switch. Ora:
  - SVNAssist esegue cleanup, attende 2 secondi e ripete lo switch una volta.
  - Se lo switch resta a metà, l'errore lo dice e indica di non usare Revert. Il pulsante **Completa switch** esegue cleanup e lo stesso switch.
  - L'intestazione mostra "ramo (switch incompleto)" e il selettore indica la destinazione come "(switch incompleto)". Lo stato resta dopo la chiusura di Visual Studio.
  - Uno switch fallito senza toccare la working copy (URL sbagliato, credenziali) resta un errore normale.
  - L'errore E155009 propone Esegui Cleanup anche fuori dallo switch.
- **Errori su una riga.** Prima: gli errori lunghi comparivano troncati su una riga. Ora: vanno a capo nella barra in basso.

## 0.3.1 (2026-11-12)

Contenuti: correzioni su Annulla righe, controllo delle nuove revisioni e file di log. Si installa sopra la 0.3.0.

Installazione: come la 0.2.0.

### Modifiche

- **Log dell'host.** Il log viene scritto nella cartella dei log di SVNAssist, un file per giorno. Più istanze di Visual Studio possono scriverlo insieme. Il vecchio file di log non è più usato.
- **Diagnostica del pulsante Annulla nel diff.** Il log riporta i ruoli della vista, se il visualizzatore è stato trovato, il numero di differenze e di pulsanti creati.

### Correzioni

- **Ctrl+Z dopo Annulla le righe.** Prima: Ctrl+Z non annullava l'operazione se il file era aperto. Ora: se il file è aperto (editor o diff) la modifica viene applicata al buffer con un'unica operazione annullabile e poi salvata. Se il file non è aperto, viene scritto su disco come prima.
- **Controllo delle nuove revisioni.** Prima: partiva anche con Visual Studio in secondo piano. Ora: non parte in secondo piano; tornando in primo piano controlla subito se l'ultimo controllo è più vecchio dell'intervallo.

Limiti noti:

- Un file aperto solo come pannello di un diff, senza finestra editor propria, viene ancora riscritto su disco: Ctrl+Z non lo annulla.
- Con modifiche non salvate, le righe di "modifica successiva/precedente" possono spostarsi.

## 0.3.0 (2026-11-12)

Contenuti: Switch, Merge da un branch, risoluzione dei conflitti, Annulla righe nel diff, indicatore della revisione, Recenti, Genera con AI su tutte le modifiche.

Installazione: come la 0.2.0. Se è installata la 0.2.0, viene aggiornata. Client svn 1.8 o successivo.

### Novità

- **Switch.** Il ramo corrente è sempre visibile in SVN Changes. **Switch...** si apre da Changes o da Extensions > SVNAssist.
  - Il selettore mostra gli ultimi usati e ha la ricerca.
  - La vista estesa, per repository con centinaia di branch e tag, ha filtri per nome, tipo, autore e periodo e l'ordinamento per nome, data, revisione o autore.
  - Il layout del repository (trunk/branches/tags) è configurabile, anche con il progetto alla radice o in una sottocartella.
- **SVN Merge...** Si sceglie il branch e il Log si apre come documento con le sole revisioni da unire.
  - **Anteprima** esegue una simulazione senza modificare i file.
  - **Merge tutto** e **Merge selezionate** (cherry-pick).
  - Se la working copy ha modifiche o revisioni miste, un messaggio lo spiega e offre **SVN Revert di tutto…** e **SVN Update ora**.
  - **Annulla merge** dal banner, con conferma ed elenco dei file.
  - Il messaggio nello stile di TortoiseSVN ("Merged revision(s) 8-10 from …") viene salvato nei Recenti.
- **Conflitti.** Il riquadro Conflitti in SVN Changes offre per ogni file: **Apri editor di merge** (editor a 3 vie di Visual Studio), **Usa la mia**, **Usa la loro**, **Segna come risolto**.
  - I conflitti ad albero sono raggruppati, con **Segna tutti come risolti**.
  - I file di appoggio creati da svn stanno sotto il file in conflitto e non tra i non versionati.
- **Annulla le singole righe.** Un pulsante Annulla accanto a ogni blocco del diff, oppure tasto destro > **SVN: Revert Selected Changes** su una selezione.
- **Modifica successiva / precedente nel diff.** Alt+F8 e Shift+Alt+F8. Le scorciatoie si cambiano nelle opzioni.
- **Indicatore della revisione.** In basso in SVN Changes: verde se la working copy è all'ultima revisione; arancione, con "disponibile rN — SVN Update", se altri hanno committato. Il controllo è di sola lettura, ogni 5 minuti; l'intervallo si cambia o si disattiva in Tools > Options.
- **Recenti.** Pannello con ricerca e anteprima degli ultimi 25 messaggi di commit per repository.
- **Revert di tutto per sezione.** Il tasto destro su Changes o su Staged offre **SVN Revert di tutto…**, con conferma.
- **Genera con AI su tutte le modifiche.** I diff grandi vengono divisi in blocchi, riassunti e ricomposti in un unico messaggio (titolo e elenco per area), anche con centinaia di file. Il messaggio segue le regole di commit del progetto e quelle globali, per esempio Conventional Commits.

### Modifiche

- Il Log si apre sempre nell'area documenti, accanto ai diff.
- Il doppio click su un file aggiunto o non versionato apre il file intero.
- I messaggi di esito scompaiono dopo qualche secondo; gli errori restano.
- Il sottomenu SVN di Esplora soluzioni è stato rimosso, perché le azioni sono disponibili in SVN Changes.

### Correzioni

- **Genera con AI, Copilot.** Prima: errore "No response was returned". Ora: nuovo tentativo con una richiesta più piccola e messaggio di errore.
- **Genera con AI, provider compatibili con OpenAI.** Prima: errore "'0' is an invalid start of a value". Ora: nuovo tentativo con una richiesta più piccola e messaggio di errore.
- **Genera con AI, formato.** Prima: il messaggio generato era racchiuso in un blocco di codice. Ora: il blocco non viene aggiunto.
- **Finestre ripristinate all'avvio.** Prima: una finestra di SVNAssist ripristinata da Visual Studio poteva dare l'errore "Failed to find the tool window". Ora: se la finestra non si crea, il motivo compare nella finestra stessa.

Limiti noti:

- Crea branch/tag e una procedura guidata per il merge non sono presenti.
- Su repository molto lenti Switch e Merge non hanno l'avanzamento.
- Provata su Visual Studio 2026 (18.x); Visual Studio 2022 dichiarata, non provata.

## 0.2.0 (2026-11-12)

Contenuti: pannello SVN Changes, Log come documento, diff di Visual Studio, Update to revision, Cleanup, Lock / Unlock, login SVN, procedura guidata per l'AI, temi, lingua.

### Novità

- **Pannello SVN Changes in stile Git.** Mostra i file in un albero, con le sezioni Staged, Modifiche e Non versionati. Il pannello ha un filtro e si usa da tastiera (frecce, Spazio, Invio; Canc elimina con conferma). Il pulsante di commit è "Commit All" se Staged è vuoto, altrimenti "Commit Staged (n)", dove n è il numero di file in Staged. Ogni azione mostra un messaggio di stato.
- **Log come documento.** Show Log si apre come documento nell'area editor di Visual Studio, con una tabella delle revisioni. Filtri per autore, testo, percorso e date. Per ogni revisione sono elencati i file cambiati. Ctrl+click su due revisioni le confronta. Il comando è disponibile anche per file e cartelle da Esplora soluzioni.
- **Diff di Visual Studio.** Le differenze tra working copy, revisioni e cartelle si aprono nel visualizzatore di Visual Studio. Per il diff non è richiesto TortoiseSVN.
- **Update a revisione, Cleanup, Lock / Unlock.**
  - "SVN Update to revision": si sceglie la revisione da un elenco.
  - "SVN Cleanup": comando del menu di Visual Studio. Se la working copy risulta bloccata, compare anche il pulsante Cleanup.
  - "Lock / Unlock": blocca e sblocca i file.
- **Login SVN.** La password viene chiesta solo se quella salvata nella cache di Subversion manca o è scaduta. Con l'autenticazione integrata di Windows non viene mai chiesta. La cache è la stessa usata da TortoiseSVN.
- **Procedura guidata per l'AI.** Passi: scelta del servizio (GitHub Copilot, Claude Code, Claude API, GitHub Models), installazione dei prerequisiti mancanti, login, scelta del modello. Si riapre da Extensions > SVNAssist > "Change AI Provider...". I prerequisiti sono indicati in verde o in rosso e sono cliccabili. Per GitHub Models il modello usato è openai/gpt-4o-mini.
- **Temi.** Light, Dark, Blue o High Contrast. Il cambio si applica senza riavviare Visual Studio.
- **Lingua.** Italiano o English, da Extensions > SVNAssist > Language / Lingua oppure da Tools > Options. "Automatica" segue la lingua di Visual Studio. Il cambio si applica senza riavviare Visual Studio e riguarda finestre, messaggi del servizio, dialoghi e impostazioni. I nomi dei comandi SVN e i messaggi del programma svn non cambiano. La lingua dei messaggi di commit generati con AI è un'impostazione separata.

### Modifiche

- **Modelli AI da menu a tendina.** Il modello si sceglie da un menu a tendina (Claude, Copilot, GitHub Models). Il modello predefinito di Claude è Sonnet. Prima il predefinito era Opus.
- **Prerequisiti per provider.** Nella procedura guidata sono mostrati solo i prerequisiti del servizio scelto, con note su login, chiave e costo.
- **Modello salvato non più in elenco.** Se il modello salvato non compare più nell'elenco, si usa il modello predefinito.
- **Voci di menu in inglese.** "Change AI Provider...", "Diff with BASE", "Show Log" e "Add to Ignore List" sono in inglese standard di SVN.

### Correzioni

- **Temi Dark e Blue.** Prima: testo nero su sfondo nero. Ora: le finestre Changes e Log usano i colori di Visual Studio.
- **Genera con AI.**
  - Errori e annullamenti: prima venivano mostrati "OK" senza messaggio. Ora il motivo compare nella barra di stato.
  - Login: prima, dopo la chiusura del popup una volta, non si apriva più nulla. Ora il popup ricompare a ogni tentativo.
  - AI non configurata: propone il login dal terminale (con GitHub CLI o con Claude Code), in alternativa un token.
  - File aggiunti, eliminati, vuoti o binari compaiono nel messaggio di commit generato.
  - Con molti file modificati la generazione funziona, perché il diff viene compattato.
  - Segue le regole di commit definite nelle istruzioni del progetto per GitHub Copilot e in quelle personali per Copilot.
- **Seleziona tutto.** Prima selezionava anche i file non versionati delle cartelle di build (bin, obj). Ora seleziona solo la sezione Modifiche.
- **Working Copy Path.** Il percorso impostato in Working Copy Path ha la precedenza sul rilevamento automatico, anche nel Log.
- **Operazione già in corso.** Prima un secondo click non faceva nulla. Ora mostra "Operazione in corso…".
- **Menu del tasto destro.** Le voci si aggiornano quando cambia lo stato di un file.

### Requisiti e installazione

- Visual Studio 2026 (18.x).
- Visual Studio 2022: dichiarata, non ancora provata.
- Un client SVN sul PC che fornisca il comando svn da riga di comando: SlikSVN, TortoiseSVN con gli strumenti da riga di comando, o altro.
- Runtime .NET 10. Se manca, SVNAssist propone di installarlo, oppure apre la pagina da cui scaricarlo (.NET Runtime 10.x, Windows x64).
- GitHub Models con il token di GitHub CLI: con errore 401 o 403, creare un token con il permesso `models:read`.
- La 0.1.0 è deprecata: disinstallarla e installare la 0.2.0.

Installazione:

1. Chiudere Visual Studio.
2. Aprire con doppio click il pacchetto .vsix di SVNAssist.
3. Riavviare Visual Studio.

La demo interattiva è in un archivio separato.

## Versione 0.1.0

La 0.1.0 è deprecata e sostituita dalla 0.2.0: disinstallarla e installare la 0.2.0. Non ha una sezione propria.

## Dettagli tecnici

Il testo tecnico di ogni versione è nei file seguenti.

- 0.5.0: docs/release-notes/v0.5.0.md
- 0.4.0: docs/release-notes/v0.4.0.md (include la 0.3.2: docs/release-notes/v0.3.2.md)
- 0.3.1: docs/release-notes/v0.3.1.md
- 0.3.0: docs/release-notes/v0.3.0.md
- 0.2.0: docs/release-notes/v0.2.0.md

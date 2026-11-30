# Review SVNAssist 0.8.0 (2026-11-30)

La review non ha modificato codice. **Stato:** i punti 1-38 sono corretti nella 0.8.1 (il 39 no: costo non misurato) (il 4 con un file per ramo, scelta dell'utente); i numeri di riga e il testo sotto descrivono la 0.8.0. Carico assunto: uno sviluppatore, working copy grandi, file con lunga storia, server remoto, PC datati.

**Cosa fa il cambio:** la 0.8.0 aggiunge Show Log delle righe, blame nell'editor (chi ha scritto una riga), Azure DevOps facoltativo, merge parziale, Update dal Log e le opzioni di Visual Studio 2026.

**Come leggere:** `[V]` = riletto nel codice o riprodotto da me. Ciò che non ho ricontrollato è in "Da confermare", senza richiesta di correzione.

## Misure (repository locale `file://`, file sintetici; un server remoto sarà verosimilmente più lento, non misurato)

| File di prova | `svn blame` | `svn log --diff` (tutta la storia) |
|---|---|---|
| 3.000 righe, 150 revisioni | 6,7 s | 13,4 s |
| 20.000 righe, 400 revisioni | 185 s | 274 s |
| diff di una sola revisione (file grande) | | 0,76 s |

## Da correggere

### Azure DevOps

1. **"Collega la revisione" non funziona** [V] (`ChangesStore.cs:2328-2378`)
   - Cos'è: la casella e l'opzione che decidono se mettere il link alla revisione sul work item.
   - Problema: il valore viene letto e mai passato; il default è "sì". Casella tolta, il link viene aggiunto lo stesso e sostituisce il precedente.
   - Correzione: passare `azLinkRev` fino a `CommitInfo`, con un test.
   - Se si salta: dati su Azure cambiati contro la scelta dell'utente. Le note pubblicate promettono la casella.
2. **Il messaggio di merge tocca work item di altri** [V] (`MergeStore.cs:1244`, `AzureStore.cs:416`)
   - Cos'è: dopo un merge il messaggio proposto nei Recenti contiene i messaggi originali.
   - Problema: ogni link `_workitems/edit/N` nel testo riceve link, commento e stato. Il commento nel codice promette il contrario. Il recente scelto non aggiorna nemmeno i riquadri (`ChangesStore.cs:1291`).
   - Correzione: leggere gli id solo dall'intestazione; chiamare `OnMessageChangedAsync` dopo il recente.
   - Se si salta: work item chiusi o commentati per errore.
3. **"Stato dopo il commit" va a tutti i work item** [V] (`AzureStore.cs:329-341, 428`)
   - Problema: gli stati sono calcolati sull'ultimo collegato ma applicati a ogni id. Collego Bug 1 e Task 2, scelgo Closed: si chiudono entrambi.
   - Correzione: legare la scelta a un id e azzerarla quando esce dal messaggio.
   - Se si salta: chiusure non volute.
4. **`.svnassist` va in conflitto al secondo rientro** [V, riprodotto con svn] (`BranchLinks.cs:95`)
   - Problema: due rami aggiungono una riga nello stesso punto; il merge del primo passa, il secondo dà conflitto di testo.
   - Correzione: un file per ramo (leggendo il vecchio come ripiego), oppure unire le righe in automatico dopo il merge.
   - Se si salta: conflitti su un file nascosto, anche per chi non usa Azure.
5. **Azure lento blocca il Log** [V] (`LogStore.cs:805`; timeout HTTP 4 minuti, `AiServiceFactory.cs:41`)
   - Correzione: mostrare il Log subito, badge dopo, timeout di circa 15 s su ogni chiamata Azure.
   - Se si salta: VPN ferma = Log fermo.

### Blame, "Who Changed", Show Log delle righe

6. **Il blame non si può annullare** [V] (`RpcContract.cs:43-49`, `BackendServer.cs:364`, `BlameMargin.cs:124-176`)
   - Problema: Spegni o chiusura dell'editor lasciano `svn` al lavoro, senza timeout. Salvare durante il calcolo ne avvia un secondo.
   - Correzione: token di annullamento sulle 3 chiamate, uno per margine; niente doppio avvio.
   - Se si salta: minuti di processi inutili sul PC e sul server.
7. **Muovere il cursore lancia una ricerca per ogni riga** [V] (`BlameMargin.cs:237-260`, `LineOrigin.cs:28-95`)
   - Problema: nessun ritardo né annullo. Ogni riga nuova fa un `svn log`; per righe da merge fino a 80 diff, 8 alla volta per riga.
   - Correzione: cercare l'origine solo se il cursore resta circa 400 ms; cache per revisione; un solo limite globale.
   - Se si salta: freccia giù su 30 righe = decine di processi insieme.
8. **"Who Changed This Line" sembra non fare nulla** [V] (`SVNAssistPackage.cs:453-476`)
   - Problema: nessun avanzamento né annullo; il popup arriva anche 3 minuti dopo. Mostra l'autore del merge, il margine quello originale.
   - Correzione: il comando accende il margine; cancellare `WhoTouchedLineAsync`.
   - Se si salta: l'utente ripreme e avvia altri blame.
9. **Lo stesso blame si calcola due volte** [V] (`LogStore.cs:547`)
   - Problema: il Log non usa la cache del margine (su file grande altri 185 s). Inoltre la chiave è percorso + revisione della working copy: dopo uno switch alla stessa revisione il margine può mostrare il blame dell'altro ramo (dedotto).
   - Correzione: passare a `LogStore` le stesse istanze `Blame` e `LineOrigin`; chiave di cache su URL + ultima revisione in cui il file è cambiato (`Blame.cs:74`).
   - Se si salta: attese doppie, e ogni update azzera la cache.
10. **Riga non committata: scarica tutta la storia per dire "non ha storia"** [V] (`LogStore.cs:553`)
    - Cos'è: Show Log su una riga appena scritta.
    - Problema: parte la via lenta sull'intero file.
    - Correzione: rispondere subito.
    - Se si salta: su file grande, blame più 274 s di attesa per nulla.

### Pannello

11. **"Annulla" in Branch/Tag crea il ramo lo stesso** [V] (`ops.js:129,150`, `ChangesStore.cs:2696-2721`)
    - Problema: durante "Creazione…" Annulla e X chiudono la finestra; la copia prosegue e passa al nuovo ramo.
    - Correzione: disabilitare i due pulsanti mentre lavora.
    - Se si salta: operazione sul server che l'utente crede annullata.
12. **Annullamenti e avvisi in verde, spariscono dopo 5 s** [V] (`changes.js:60-67`)
    - Problema: "Commit annullato" ha la spunta verde; "completato… ATTENZIONE: fai SVN Update" sparisce col suo pulsante.
     - Correzione: il backend dice il tipo di messaggio; chi ha un pulsante non scade.
    - Se si salta: l'utente compila o consegna senza aver fatto Update.
13. **"Annulla ricerca" nel Log è finto sul caricamento normale** [V] (`log.js:111`, `LogStore.cs:213`)
    - Problema: scrive "annullata", `svn log` continua e poi i risultati compaiono.
    - Correzione: stesso annullo anche per il caricamento.
    - Se si salta: l'utente non si fida più del pulsante.

### Opzioni

14. **La lingua scelta dal menu torna indietro** [V] (`SVNAssistPackage.cs:546`)
    - Cos'è: il menu Lingua di SVNAssist.
    - Problema: non scrive nelle nuove opzioni; al ritorno su VS torna il valore vecchio.
    - Correzione: una riga, `Unified?.Write("uiLanguage", value)`.
    - Se si salta: la scelta della lingua non resta.

## Dovrebbe essere corretto

15. **Riga sbagliata con modifiche non salvate** [V in parte] (`BlameMargin.cs:176-204, 330-340`)
    - Problema: premo Invio in cima e ogni riga mostra l'autore della precedente. Dopo update o revert la mappa resta vecchia. "Who Changed" e menu del margine non salvano.
    - Correzione: tradurre la posizione del cursore sul testo caricato; ricaricare anche quando il file cambia da disco.
    - Se si salta: autore sbagliato mostrato come certo.

16. **Una chiave API o il token non si possono più cancellare** [V] (`WizardStore.cs:521`)
    - Problema: la vecchia pagina non c'è più e la procedura salva solo valori non vuoti. La chiave revocata resta.
    - Correzione: pulsante "Cancella chiave".
    - Se si salta: una chiave revocata continua a essere usata.

17. **Commit e Branch/Tag senza Annulla né avanzamento** [V il commit] (`SvnService.cs:237`). Il commento dice "l'utente può annullare", ma non può. Usare la finestra di avanzamento esistente.
18. **Merge: preparazione e anteprima non si annullano** [V l'anteprima] (`MergeStore.cs:520-668`).
19. **Selezione di più righe = una sola revisione** [V] (`LogStore.cs:555-578`). Le note lo dicono, il messaggio dice "N revisioni hanno toccato le righe". Decidere: aggiungere "Mostra tutta la storia" (annullabile, con avviso sui tempi) oppure cancellare la via lenta.
20. **Errori nella via veloce ripiegano sulla più lenta** [V] (`LogStore.cs:580`). Rete caduta = secondo tentativo da minuti. Mostrare l'errore.
21. **Il filtro del Log resta attivo nello Show Log righe** [V] (`LogStore.cs:764`): può dire "Nessuna revisione". Azzerarlo.
22. **Errori e timeout dell'origine restano in cache** [V in parte] (`LineOrigin.cs:60-113`). "Ricalcola" non li corregge.
23. **`az` (Azure CLI) resta vivo dopo timeout o annullo** [V] (`AzureAuth.cs:74-85`); l'errore dice "non installato". Chiudere il processo.
24. **`az` e rete ripetuti** [V] (`AzureAuth.cs:59`, `AzureStore.cs:209-247`): errori non memorizzati, richieste parallele. Un solo tentativo condiviso, errore tenuto 60 s.
25. **Testo e scelte Azure fuori tempo** [V]: testo scritto durante "Cerca" sovrascritto; Invio sceglie un suggerimento vecchio; la tendina si riapre dopo Esc; token incollato cancellato dal ridisegno (`ChangesStore.cs:1217-1251`, `azure.js:179-225`).
26. **`.svnassist` entra in qualunque commit** [V] (`ChangesStore.cs:2210`), anche con selezione parziale; il collegamento in attesa si toglie prima di scriverlo, e un errore di lettura del file lo fa riscrivere da vuoto (`ChangesStore.Branch.cs:47-66`, `BranchLinks.cs:112`). Includerlo solo se la modifica è di SVNAssist; in scrittura non ignorare l'errore.
27. **Scorrendo le revisioni i diff vecchi continuano** [V] (`LogStore.cs:1260`). Annullare il precedente.
28. **Opzioni: ogni ritorno su VS può risalvare e ricontrollare tutto** [V la logica] (`UnifiedOptions.cs:141`): basta un campo modello vuoto o uno spazio in più. Confrontare valori normalizzati.
29. **Primo avvio: i controlli dei prerequisiti vengono prima del primo `svn status`** [V] (`ChangesStore.cs:1549`). Invertire.
30. **Lavoro inutile** [V]: la procedura guidata ricontrolla ogni 4 s anche se il controllo precedente non è finito (`changes.js:421`, `WizardStore.cs:391`); offline, ogni ritorno su VS ritenta il controllo delle nuove revisioni (`RevisionWatch.cs`).
31. **Update annullato durante il conteggio fa cleanup e allarma** [V]; Annulla attivo ma inutile durante il refresh finale; update dal Log senza Annulla nel Log (`ChangesStore.cs:2551`).
32. **Tab e Azure illeggibili col tema chiaro** [V variabili inesistenti; resa non vista] (`panel.css:463-481`): `--border`, `--muted`, `--accent`, `--bg-sub` non esistono. Usare quelle di `tokens.css`.
33. **Messaggi che rimandano a campi spariti** [V per Anthropic] (`PrerequisitesService.cs:89`).

## Pulizia (facoltativo)

34. **Codice morto della vecchia pagina opzioni** [V irraggiungibile]: `settings.js` (97 righe), `settings.test.mjs` (32), blocco in `HostService.cs:92-180`, parti di `OptionsPage.cs`. Non rinominare `SvnAssistOptions`: dal nome dipende il registro.
35. **Merge con troppi ingressi** [V]: togliere la voce "SVN Merge parziale…" (`changes.js:182`) e il comando doppione; resta "Solo una cartella…".
36. **Tab Azure sempre visibile** anche se non configurato [V] (`changes.js:367`): mostrarla solo se attivo.
37. **Documenti con VS 2022** [V]: `docs/STACK.md:86,282,293`, `DESIGN.md:299`, `docs/ROADMAP.md:29,367`, `prompt.md:65,85`.
38. **Barra di avanzamento ridisegnata a ogni riga di svn** [V il ridisegno; effetto a schermo non visto] (`ops.js:177`): aggiornare solo righe e contatore.
39. **Conteggio file prima dell'update** (`svn status -u`): un giro in più sul server. 0,14 s su una copia di un file; su copie grandi non misurato.
## Da confermare

Segnalato dai revisori, non ricontrollato da me.
- (confermati e corretti nella 0.8.1: "Prepara la chiusura" che riapriva un item chiuso e la rimozione di un link altrui)
- "Annulla" usato con tre significati; Cleanup con lingue mescolate.
- Duplicati: `copyText`, gestione del tasto Tab, default delle opzioni in più punti.

## Cosa si può annullare

| Operazione | Avanzamento | Annulla funziona | Controllo |
|---|---|---|---|
| Update, Switch | finestra | sì (vedi 31) | [V] in parte |
| Merge, esecuzione | finestra | sì, a fine passaggio | revisore |
| Merge, anteprima | minimo | no | [V] |
| Commit | solo testo | no | [V] |
| Branch/Tag | "Creazione…" | no, il pulsante inganna | [V] |
| Log, caricamento | spinner e secondi | no, pulsante finto | [V] |
| Show Log righe | passi e secondi | sì | [V] |
| Blame nel margine | secondi | no | [V] |
| Who Changed This Line | nessuno | no | [V] |
| Elenco rami | spinner | chiude soltanto | revisore |
| Messaggio AI | spinner | no | revisore |

## VS 2022

Rimosso nel codice [V]: il manifest accetta solo `[18.0,19.0)`. Il riferimento SDK 17.14 e la ricerca del merge tool nelle cartelle "2022" non sono supporto dichiarato. Restano i documenti (37).

## SOLID e manutenibilità

I problemi concreti sono due cache di blame separate (9), la logica Azure sparsa tra `ChangesStore` e `AzureStore` (da cui 1) e la logica del filtro e dell'annullamento diversa per ogni operazione (13, 17, 18). `ChangesStore` è grande (circa 4.000 righe) ma non ho un motivo concreto per proporne la divisione adesso.

## Facilità d'uso, onestamente

- **Bene:** la finestra di avanzamento non inventa percentuali; annullare lì chiude davvero `svn`; il merge interrotto spiega i passi; le azioni distruttive chiedono conferma.
- **Male:** è un pannello per chi conosce già TortoiseSVN. È denso, molte spiegazioni stanno solo nei tooltip, Switch è nascosto dietro il nome del ramo.
- **Fiducia:** alcune attese non si fermano o fingono di fermarsi (6, 11, 13, 17) e un avviso importante può sparire in verde (12).
- **Blame e Show Log righe:** su file medi sono usabili con attese di secondi; su file grandi con lunga storia, così come sono, no.
- **Posizione del blame:** testo in fondo alla riga del cursore, giusto. Pulsante nella barra in basso: poco visibile ma accettabile. Lì lascerei solo "Blame" e lo stato, senza ripetere il testo. Cliccare il testo in fondo alla riga oggi apre lo Show Log (`BlameMargin.cs:102`): lo toglierei, l'azione è nel menu.

## Come velocizzare

1. Cache unica di blame e origine (misurato il costo evitato: fino a 185 s).
2. Annullo e ritardo sul cursore (6, 7).
3. Risposta immediata per le righe non committate (10).
4. Proposta, non misurata: per una riga, risalire prima le ultime N revisioni con `LineHistory.Trace` (0,76 s l'una) e fare il blame completo solo se non basta. Conviene per modifiche recenti.

## Esito

**Serve una 0.8.1**: tutti i punti 1-14. Prima 1-4 (dati su Azure e conflitti), poi 6-10 (blame), poi 5 e 11-14. Il 14 è una riga.

**Pulizia possibile:** circa 260 righe: `settings.js` 97, il suo test 32, `HostService.cs` 89 (34), `WhoTouchedLineAsync` 28 (8), `mergeOpenPartial` 14 (35).

**Non controllato:** niente provato dentro Visual Studio. Da provare: opzioni dopo il primo avvio (la migrazione può perdere valori se il salvataggio fallisce, `UnifiedOptions.cs:193`); cambio tema in Tools > Options senza uscire da VS; margine blame nelle viste diff e Peek. Azure mai provato contro un servizio vero.

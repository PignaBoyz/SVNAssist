# Checklist 0.9.3

Da provare in Visual Studio 2026, su una working copy di prova. Segna **OK**, **KO** o **Saltato**.

| # | Cosa fare | Risultato atteso |
|---|---|---|
| 1 | Changes, doppio click su un file modificato: freccia accanto a un blocco. | Il blocco torna come in BASE, il file è salvato, Ctrl+Z lo riporta. |
| 2 | Stesso diff, seleziona una sola riga e premi la freccia. | Torna solo quella riga. |
| 3 | Come 1 con il diff in linea (inline). | Come 1. |
| 4 | Tasto destro su file, cartella, progetto e solution. | C'è il sottomenu **SVN** con tutte le voci; fuori da una working copy non compare. |
| 5 | **SVN > Revert...** su una cartella con più file modificati. | Elenco dei file, conferma, percorso della patch di sicurezza. |
| 6 | Log, merge di più revisioni con conflitti, “Fermati al primo”. | Si ferma sul conflitto; **Continua merge** riprende. |
| 7 | Come 6 con “Applica tutto, risolvi alla fine”. | Applica tutto; si ferma solo se le revisioni rimaste toccano file in conflitto. |
| 8 | PC senza svn e senza diritti di amministratore. | L'estensione funziona con svn incluso. |
| 9 | Stesso PC: **Installa Azure CLI**, poi **Accedi (az login)**. | Installazione senza richiesta di amministratore, accesso riuscito. |
| 10 | Copia di branch e percorso, scorciatoie nei campi di testo (0.9.2). | Come nella 0.9.2. |

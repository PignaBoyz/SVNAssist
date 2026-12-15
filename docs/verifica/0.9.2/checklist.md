# Checklist di collaudo 0.9.2

Parti dentro Visual Studio mai provate prima del collaudo (compilano in CI, non sono state eseguite).

1. **Ctrl+P / Ctrl+Q / F5** con il focus in SVN Changes: arrivano a Visual Studio. Nel messaggio di commit: `#`, `@`, Ctrl+C/V funzionano ancora.
2. **Azure, primo login**: `az login`, tornare in Visual Studio senza riavviare: la parte Azure compare, l'opzione è spuntata, il progetto resta salvato dopo "Fatto" e riapertura.
3. **Azure, lettura**: durante la lettura di organizzazioni e progetti compare il messaggio centrale con la barra indeterminata.
4. **Switch**: la solution si chiude (richiesta di salvataggio), lo switch finisce, la solution si riapre da sola. Con l'opzione spenta, nessuna chiusura.
5. **Cartelle rimaste**: switch tra due rami con cartelle diverse e file non versionati dentro: l'albero mostrato è giusto; "Tienile" lascia tutto, "Elimina" toglie le cartelle.
6. Se qualcosa non va: inviare `%LOCALAPPDATA%\SVNAssist\logs`.

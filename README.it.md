# SVNAssist: estensione SVN (Subversion) per Visual Studio 2026

**Se la tua squadra tiene il codice in SVN e lavori con Visual Studio, SVNAssist ti fa fare tutto nella stessa finestra.** Vedi quali file hai modificato, li mandi sul server, ricevi il lavoro dei colleghi e risolvi i conflitti da un pannello accanto al codice. Gratuito e open source.

**[▶ Guarda la demo](https://pignaboyz.github.io/SVNAssist/demo/svnassist-demo.html?lang=it)** (circa 4 minuti in 6 capitoli brevi, nel browser, senza installare niente) · **[Scarica](https://github.com/PignaBoyz/SVNAssist/releases/latest)** · [Read in English](README.md)

<img src="docs/img/it/changes.png" width="420" alt="Il pannello di SVNAssist in Visual Studio: file modificati, messaggio di commit e pulsante Commit">

## Fa per me?

**SVN** (Subversion) è un sistema che conserva su un server tutte le versioni dei file di una squadra, come fa Git in un modo diverso. Visual Studio gestisce già Git, ma non SVN: di solito si passa a un altro programma, come TortoiseSVN, per ogni operazione.

SVNAssist fa per te se:

- il tuo progetto è in un repository **SVN**;
- usi **Visual Studio 2026** su Windows.

Non fa per te se il codice è in Git, compresi i repository Git su GitHub o Azure DevOps: quelli Visual Studio li gestisce già.

Puoi continuare a usare TortoiseSVN sulla stessa cartella: SVNAssist non cambia il modo in cui è salvato il progetto.

## Per iniziare

1. Scarica il file `.vsix` dall'[ultima versione](https://github.com/PignaBoyz/SVNAssist/releases/latest), fai doppio click e riavvia Visual Studio.
2. Apri la tua solution, nella cartella che usi già con SVN.
3. Scegli **Extensions > SVNAssist > SVN Changes**. Il pannello elenca i file che hai modificato.
4. Premi **+** sui file da mandare, scrivi un breve messaggio e premi **Commit**. Per mandarli tutti, salta il **+** e premi **Commit All**.

Se sul computer manca qualcosa, il pulsante **Prerequisiti** in fondo al pannello diventa rosso e ti aiuta a installarlo.

### Cinque parole di SVN, in breve

| Parola | Significato |
|--------|-------------|
| **Working copy** | la cartella del progetto sul tuo computer |
| **Commit** | mandare le tue modifiche sul server |
| **Update** | ricevere le modifiche mandate dai colleghi |
| **Branch** (ramo) | una linea di lavoro separata, da riunire poi con un **merge** |
| **Conflitto** | tu e un collega avete cambiato le stesse righe, e qualcuno deve scegliere |

## Cosa puoi fare

| Voglio... | Dove |
|-----------|------|
| vedere cosa ho cambiato in un file | doppio click sul file nel pannello |
| annullare solo alcune righe | selezionale nel diff > tasto destro > **SVN: Revert Selected Changes** |
| ricevere le modifiche dei colleghi | **SVN Update** in alto nel pannello |
| vedere la storia del progetto | **Show Log** in alto nel pannello |
| sapere chi ha cambiato una riga | tasto destro nel codice > **SVN: Who Changed This Line** |
| risolvere un conflitto | **Conflitti** nel pannello: tieni la mia, la loro, entrambe, o apri l'editor di merge |
| passare a un altro ramo | click sul nome del ramo in alto nel pannello |
| creare un branch o un tag | menu **⋯** > **SVN Branch/Tag...** |
| unire un ramo | menu **⋯** > **SVN Merge...**, con anteprima; può fermarsi al primo conflitto o arrivare in fondo |
| mettere da parte il lavoro | tasto destro sui file > **Shelve...** |
| passare modifiche a qualcuno senza commit | **Create Patch...** e **Apply Patch...** |
| lavorare su un file, una cartella o un progetto | tasto destro in Esplora soluzioni > **SVN** |

SVNAssist avvisa anche prima dei guai: quando i colleghi hanno mandato modifiche che non hai ancora, quando un file contiene ancora un conflitto e prima di un'operazione che scarterebbe il tuo lavoro.

## Facoltativo: il messaggio di commit lo scrive l'AI

**Genera con AI** legge le modifiche che stai per committare e propone il messaggio. Puoi correggerlo, oppure ignorare il pulsante: tutto il resto funziona senza AI.

Si collega un servizio che hai già; la procedura guidata è in **Extensions > SVNAssist > Change AI Provider...**

| Servizio | Cosa serve |
|----------|------------|
| GitHub Copilot | un abbonamento Copilot |
| Claude Code | un abbonamento Claude |
| Claude API | una API key Anthropic (a consumo) |
| Gemini | una API key di Google AI Studio |
| Compatibile OpenAI | GitHub Models, OpenAI, Azure OpenAI, oppure Ollama sul tuo computer |

Finché non premi un pulsante AI non viene inviato niente. Per i messaggi di commit SVNAssist ti chiede anche conferma, una volta per sessione di Visual Studio. Con il provider su `auto` usa i servizi già disponibili sul tuo computer, in ordine: se il primo non risponde, prova il successivo. Ogni chiave va solo al suo servizio. Per dare all'AI le regole della tua squadra, scrivile in `.github/copilot-instructions.md`.

## Facoltativo: work item di Azure DevOps

Alcune squadre tengono il codice in SVN e l'elenco di attività e bug (i *work item*) in Azure DevOps. SVNAssist può collegare le due cose: scegli il work item mentre scrivi il messaggio e il commit resta collegato. Puoi anche portarlo allo stato successivo.

Resta spento finché non lo attivi da **Collega Azure DevOps…** nel pannello. Se non usi Azure DevOps puoi saltarlo.

## Requisiti

- **Visual Studio 2026** (18.x) su Windows.
- **Runtime .NET 10**: se manca, SVNAssist propone di installarlo.
- **SVN**: già incluso. Se hai TortoiseSVN con gli strumenti a riga di comando, SVNAssist usa quello.

## Impostazioni

Di solito non serve cambiare niente, ma alcune funzioni utili partono spente, come il riassunto AI di cosa sta per entrare prima di un update. **[Opzioni e funzioni nascoste](https://pignaboyz.github.io/SVNAssist/opzioni.html)** le spiega in parole semplici.

Le opzioni sono in **Tools > Options > SVNAssist**; la lingua (italiano o inglese) è in **Extensions > SVNAssist > Language / Lingua**.

| Impostazione | Predefinito | Cosa fa |
|--------------|-------------|---------|
| Provider AI per i commit message | `auto` | quale servizio AI usare |
| Lingua dei commit message | `auto` | lingua dei messaggi scritti dall'AI |
| Riassunto AI prima di SVN Update | spento | mostra cosa sta per entrare prima di aggiornare, con un riassunto AI su richiesta |
| Modello e costo nel messaggio | spento | dopo la generazione, mostra sotto il messaggio il modello AI e il suo costo |
| Modalità leggera | spento | meno controlli continui, per computer lenti o solution molto grandi |
| Layout del repository | `trunk/branches/tags` | nomi delle cartelle dei rami sul server |
| Controllo nuove revisioni (minuti) | 5 | ogni quanto cercare modifiche dei colleghi; 0 = mai |
| Working Copy Path | vuoto | cartella del progetto, se non viene rilevata dalla solution |

## Aiuto e novità

- Qualcosa non funziona o hai un'idea: [apri una segnalazione](https://github.com/PignaBoyz/SVNAssist/issues).
- Cosa è cambiato in ogni versione: [CHANGELOG.md](CHANGELOG.md).
- Tutte le funzioni in dettaglio: [docs/FUNZIONALITA.md](docs/FUNZIONALITA.md).

## Sostieni il progetto

SVNAssist è gratuito. Se ti fa risparmiare tempo, puoi [offrirmi un caffè](https://buymeacoffee.com/pignaboyz) ☕. È facoltativo e non sblocca niente: tutte le funzioni sono già disponibili per tutti.

## Per chi sviluppa

Questa parte serve solo a chi vuole modificare il codice di SVNAssist.

- `src/SVNAssist.Host` (.NET Framework 4.7.2): il pacchetto per Visual Studio, con finestre WebView2.
- `src/SVNAssist.Backend` (.NET 10): esegue `svn.exe` e parla con i servizi AI.
- `src/SVNAssist.UI.Web`: l'interfaccia, usata anche dalla demo.

```bash
dotnet test tests/SVNAssist.Tests/SVNAssist.Tests.csproj
node --test tests/ui-web/*.test.mjs
node tools/build-demo.mjs
```

I test di integrazione richiedono `svn.exe` nel PATH. Altro: [architettura](DESIGN.md), [come si costruisce il VSIX](docs/host.md), [protocollo dell'interfaccia](docs/ui-protocol.md), [note di rilascio](docs/release-notes/GUIDA.md), [roadmap](docs/ROADMAP.md).

## Licenza

[MIT](LICENSE)

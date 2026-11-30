# Collaudo 0.8.1

Collaudo solo automatico, per scelta dell'utente (eventuali problemi arrivano come bug). Prove manuali previste: `docs/collaudo/COLLAUDO-0.8.1.md`.

## Verifiche automatiche (locale, Windows, 2026-11-30)

| # | Area | Verifica | Esito |
|---|------|----------|-------|
| 1 | Build Backend e test | `dotnet build tests/SVNAssist.Tests` Release, 0 avvisi | ✅ |
| 2 | Test xUnit | `dotnet test` (anche con svn vero) | ✅ 1128/1128 |
| 3 | Test UI web | `node --test "tests/ui-web/*.test.mjs"` | ✅ 212/212 |
| 4 | Pacchetto VSIX | `MSBuild src/SVNAssist.Host` Release | ✅ |

## Non provato (nessuna prova manuale)

- Dentro Visual Studio: blame (annullo, ritardo sul cursore, righe non salvate), **Who Changed This Line**, lingua, opzioni e chiavi salvate dopo la rimozione della vecchia pagina, finestra di avanzamento.
- Azure DevOps contro un servizio vero (anche il nuovo controllo sulla rimozione dei link).
- Il test di **Collega la revisione** copre il servizio, non il passaggio dal commit.
- La richiesta di accesso con Azure CLI può durare fino a 60 secondi, fuori dal limite di 15.

# Collaudo 0.8.0

Collaudo solo automatico, per scelta dell'utente (eventuali problemi arrivano come bug). Prove manuali previste: `docs/collaudo/COLLAUDO-0.8.0.md`.

## Verifiche automatiche (CI Windows, run 256, commit `6894d1c`, 2026-11-30)

| # | Area | Verifica | Esito |
|---|------|----------|-------|
| 1 | Build Backend e test | `dotnet build tests/SVNAssist.Tests` Release | ✅ |
| 2 | Pacchetto VSIX | `msbuild src/SVNAssist.Host` Release | ✅ |
| 3 | Test xUnit | `dotnet test` | ✅ |
| 4 | Test UI web | `node --test "tests/ui-web/*.test.mjs"` | ✅ |

## Non provato (nessuna prova manuale registrata)

- Funzioni nuove dentro Visual Studio.
- Azure DevOps contro un servizio vero (configurazione automatica e rientro dei rami).

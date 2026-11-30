# Collaudo 0.9.0

Pre-release: la prova in Visual Studio la fa l'utente con `docs/collaudo/COLLAUDO-0.9.0.md`.

## Verifiche automatiche (locale, Windows)

| # | Area | Esito |
|---|------|-------|
| 1 | Build Backend e test, 0 avvisi | ✅ |
| 2 | Test xUnit (anche con svn vero) | ✅ 1158/1158 |
| 3 | Test UI web | ✅ 216/216 |
| 4 | Pacchetto VSIX | ✅ |

## Non provato

- Tutto cio' che vive dentro Visual Studio: aggancio alle rinomine, barre nell'editor, tema da Options.
- Spostamento tra progetti: probabilmente non passa dall'aggancio (resta Ripara spostamento).
- Documento aperto durante la rinomina: VS potrebbe mostrare avvisi nel breve ritorno al nome vecchio.
- Azure DevOps contro un servizio vero.

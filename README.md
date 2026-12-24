# SVNAssist: SVN (Subversion) extension for Visual Studio 2026

**If your team keeps its code in SVN and you work in Visual Studio, SVNAssist lets you do both in the same window.** You see which files you changed, send them to the server, get your colleagues' work and fix conflicts from a panel next to your code. Free and open source.

**[▶ Watch the demo](https://pignaboyz.github.io/SVNAssist/demo/svnassist-demo.html)** (about 4 minutes in 6 short chapters, in your browser, nothing to install) · **[Download](https://github.com/PignaBoyz/SVNAssist/releases/latest)** · [Leggi in italiano](README.it.md)

<img src="docs/img/en/changes.png" width="420" alt="The SVNAssist panel in Visual Studio: changed files, commit message and Commit button">

## Is it for me?

**SVN** (Subversion) is a system that keeps every version of a team's files on a server, like Git does in a different way. Visual Studio works with Git out of the box, but not with SVN: people usually switch to another program, such as TortoiseSVN, for every operation.

SVNAssist is for you if:

- your project is in an **SVN** repository;
- you use **Visual Studio 2026** on Windows.

It is not for you if your code is in Git, including Git repositories on GitHub or Azure DevOps: Visual Studio already handles those.

You can keep using TortoiseSVN on the same folder: SVNAssist does not change how your project is stored.

## Get started

1. Download the `.vsix` file from the [latest release](https://github.com/PignaBoyz/SVNAssist/releases/latest), double-click it and restart Visual Studio.
2. Open your solution, in the folder you already use with SVN.
3. Choose **Extensions > SVNAssist > SVN Changes**. The panel lists the files you changed.
4. Press **+** on the files you want to send, write a short message and press **Commit**. To send them all, leave out the **+** and press **Commit All**.

If something is missing on your computer, the **Prerequisites** button at the bottom of the panel turns red and helps you install it.

### Five SVN words, in short

| Word | Meaning |
|------|---------|
| **Working copy** | the project folder on your computer |
| **Commit** | send your changes to the server |
| **Update** | get the changes your colleagues sent |
| **Branch** | a separate line of work, to be joined back later with a **merge** |
| **Conflict** | you and a colleague changed the same lines, and someone has to choose |

## What you can do

| I want to... | Where |
|--------------|-------|
| see what I changed in a file | double-click the file in the panel |
| undo only some lines | select them in the diff > right-click > **SVN: Revert Selected Changes** |
| get my colleagues' changes | **SVN Update** at the top of the panel |
| see the history of the project | **Show Log** at the top of the panel |
| know who changed a line | right-click in the code > **SVN: Who Changed This Line** |
| resolve a conflict | **Conflicts** in the panel: keep mine, theirs, both, or open the merge editor |
| move to another branch | click the branch name at the top of the panel |
| create a branch or a tag | **⋯** menu > **SVN Branch/Tag...** |
| merge a branch | **⋯** menu > **SVN Merge...**, with a preview; it can stop at the first conflict or go to the end |
| put work aside for later | right-click the files > **Shelve...** |
| pass changes to someone without a commit | **Create Patch...** and **Apply Patch...** |
| work on a file, folder or project | right-click it in Solution Explorer > **SVN** |

SVNAssist also warns you before trouble: when colleagues have sent changes you do not have yet, when a file still contains an unresolved conflict, and before an operation that would discard your work.

## Optional: AI writes the commit message

**Generate with AI** reads the changes you are about to commit and proposes the message. You can edit it, or ignore this button altogether: everything else works without AI.

You connect a service you already have; the guided setup is in **Extensions > SVNAssist > Change AI Provider...**

| Service | What you need |
|---------|---------------|
| GitHub Copilot | a Copilot subscription |
| Claude Code | a Claude subscription |
| Claude API | an Anthropic API key (pay as you go) |
| Gemini | a Google AI Studio API key |
| OpenAI-compatible | GitHub Models, OpenAI, Azure OpenAI, or Ollama on your computer |

Nothing is sent until you press an AI button. For commit messages SVNAssist also asks you to confirm, once per Visual Studio session. With the provider set to `auto`, it uses the services already available on your computer, in order: if the first one fails, it tries the next. Each key goes only to its own service. To give the AI your team's rules for messages, write them in `.github/copilot-instructions.md`.

## Optional: Azure DevOps work items

Some teams keep the code in SVN and the list of tasks and bugs (the *work items*) in Azure DevOps. SVNAssist can connect the two: you choose the work item while writing the commit message, and the commit is linked to it. You can also move it to its next state.

It stays off until you turn it on from **Connect Azure DevOps…** in the panel. If you do not use Azure DevOps, you can skip it.

## Requirements

- **Visual Studio 2026** (18.x) on Windows.
- **.NET 10 runtime**: if it is missing, SVNAssist offers to install it.
- **SVN**: already included. If you have TortoiseSVN with its command line tools, SVNAssist uses that one.

## Settings

You usually do not need to change anything, but some useful features start turned off, such as the AI summary of what is coming in before an update. **[Options and hidden features](https://pignaboyz.github.io/SVNAssist/options.html)** explains them in plain words.

The options are in **Tools > Options > SVNAssist**; the language (English or Italian) is in **Extensions > SVNAssist > Language / Lingua**.

| Setting | Default | What it does |
|---------|---------|--------------|
| AI provider for commit messages | `auto` | which AI service to use |
| Commit message language | `auto` | language of the messages written by AI |
| AI summary before SVN Update | off | shows what is coming in before you update, with an AI summary on request |
| Model and cost in the message | off | after generating, shows the AI model and its cost below the message |
| Lightweight mode | off | fewer background checks, for slow computers or very large solutions |
| Repository layout | `trunk/branches/tags` | names of the branch folders on your server |
| New revision check (minutes) | 5 | how often to look for colleagues' changes; 0 = never |
| Working Copy Path | empty | project folder, if it is not detected from the solution |

## Help and news

- Something does not work, or you have an idea: [open an issue](https://github.com/PignaBoyz/SVNAssist/issues).
- What changed in each version: [CHANGELOG.en.md](CHANGELOG.en.md).
- All the features in detail: [docs/FUNZIONALITA.md](docs/FUNZIONALITA.md) (in Italian).

## Support the project

SVNAssist is free. If it saves you time, you can [buy me a coffee](https://buymeacoffee.com/pignaboyz) ☕. It is optional and unlocks nothing: every feature is already there for everyone.

## For developers

This part is only for those who want to change the code of SVNAssist.

- `src/SVNAssist.Host` (.NET Framework 4.7.2): the Visual Studio package, with WebView2 windows.
- `src/SVNAssist.Backend` (.NET 10): runs `svn.exe` and talks to the AI services.
- `src/SVNAssist.UI.Web`: the interface, also used by the demo.

```bash
dotnet test tests/SVNAssist.Tests/SVNAssist.Tests.csproj
node --test tests/ui-web/*.test.mjs
node tools/build-demo.mjs
```

Integration tests need `svn.exe` in the PATH. More, in Italian: [architecture](DESIGN.md), [building the VSIX](docs/host.md), [interface protocol](docs/ui-protocol.md), [release notes](docs/release-notes/GUIDA.md), [roadmap](docs/ROADMAP.md).

## License

[MIT](LICENSE)

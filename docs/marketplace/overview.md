# SVNAssist: SVN (Subversion) in Visual Studio 2026

**Your code is in SVN and you work in Visual Studio? SVNAssist puts both in the same window.** See which files you changed, send them to the server, get your colleagues' work and fix conflicts from a panel next to your code. Free and open source.

**[▶ Watch the demo](https://pignaboyz.github.io/SVNAssist/demo/svnassist-demo.html)**: about 4 minutes in 6 short chapters, in your browser, nothing to install.

![The SVN Changes panel of SVNAssist in Visual Studio](https://pignaboyz.github.io/SVNAssist/img/en/changes.png)

## What you can do

- **Commit and update**, choosing the files one by one or all together. You can see what is coming in before you update.
- **Compare** each file with its previous version, and undo a block or just a few lines.
- **Merge branches** with a preview, and resolve text conflicts and tree conflicts in one place.
- **Look at the history**: who changed what, when and why, down to the single line.
- **Create and switch branches and tags** by typing a name.
- **Put work aside** with Shelve, and share changes with patches.
- **Right-click in Solution Explorer** to use SVN on a file, folder or project.

## Optional

- **AI commit messages and summaries**, with a service you already have: GitHub Copilot, Claude, Gemini or an OpenAI-compatible service, including Ollama on your computer.
- **Azure DevOps**: link each commit to a work item and move it to its next state.

Neither is needed for the rest. See [options and hidden features](https://pignaboyz.github.io/SVNAssist/options.html).

## Get started

1. Install the extension and restart Visual Studio.
2. Open your solution, in the folder you already use with SVN.
3. Choose **Extensions > SVNAssist > SVN Changes**.

You need Visual Studio 2026 on Windows and the .NET 10 runtime, which SVNAssist offers to install if it is missing. SVN is included. You can keep using TortoiseSVN on the same folder. The interface is in English and Italian.

## Privacy

SVNAssist talks to your SVN server. Nothing goes to an AI service until you press an AI button. For commit messages it also asks you to confirm, once per Visual Studio session; the summary before an update, which is off at first, starts as soon as you press its button. In automatic mode it uses the services already available on your computer, in order: if the first one fails, it tries the next. You can choose a single service in the options. If you connect Azure DevOps, it talks to your organization there.

## Help and support

[Report a problem or suggest an idea](https://github.com/PignaBoyz/SVNAssist/issues) · [What changed in each version](https://github.com/PignaBoyz/SVNAssist/blob/main/CHANGELOG.en.md) · [Source code](https://github.com/PignaBoyz/SVNAssist)

SVNAssist is free, and every feature is there for everyone. If it saves you time, you can [buy me a coffee](https://buymeacoffee.com/pignaboyz) ☕.

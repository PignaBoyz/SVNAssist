# Changelog

List of SVNAssist changes by version, from the most recent to the oldest. Button, menu and window names are those of the interface, in English.

## 0.9.6 (2026-12-31)

Contents: switch that closes and reopens the solution, Azure DevOps that turns on by itself, Visual Studio shortcuts in the panels, cleanup with a file in use.

Installation: replaces 0.9.5.

### New

- **Switch: the solution is closed and reopened.** Before: Visual Studio kept the project files open, so a switch could stop halfway and the solution did not refresh. Now: SVNAssist closes the solution (Visual Studio asks to save), switches branch and reopens it. It is on at first and can be turned off in **Tools > Options > SVNAssist > General > Switch: close and reopen the solution**.
- **Switch: folders left on disk.** Before: folders that the new branch no longer has, but that contain unversioned files (for example `bin` and `obj`), stayed without notice. Now: at the end of the switch SVNAssist shows them as a tree and asks whether to delete them (**Delete** or **Keep them**). Folders with conflicts are not touched.
- **Azure DevOps checks itself and turns on.** Before: you had to press **Check** and then **Turn on integration**. Now: the checks start on their own when you change a field or complete the sign-in; if they pass, the integration turns on, unless you turned it off. If Azure CLI is missing, or only the sign-in is missing, the setup says so.
- **Content of new folders.** Before: only the name of an unversioned folder was shown. Now: the files it contains appear below it (200 at most), to read only; actions stay on the folder.

### Fixes

- **Visual Studio shortcuts in the panels.** Before: with the cursor in a SVNAssist panel, Ctrl+P, Ctrl+Q, F5 and the other Visual Studio shortcuts did not work. Now: they work; copy, paste, undo and the other editing keys stay with the text field.
- **Cleanup with a file in use.** Before: it stopped with svn's technical error. Now: it tries again and, if the file is still busy, it says which file it is, which program holds it open (if Windows reports it) and how to continue.
- **Change bars.** Before: they could be missing in normal Visual Studio 2026 editors. Now: only comparison windows are excluded.
- **Icons of files in new folders.** Before: in Solution Explorer, files inside an unversioned folder looked unchanged. Now: they have the icon of unversioned files.
- **Azure DevOps settings.** Before: the chosen project could disappear when going back to Visual Studio. Now: it stays saved.

## 0.9.5 (2026-12-24)

Contents: package for the Visual Studio Marketplace.

Installation: replaces 0.9.4.

### Changes

- **Package for the Visual Studio Marketplace.** Before: the Marketplace rejected the VSIX file, because it did not state the Visual Studio SDK version. Now: the file states it. The features of the extension are the same as in 0.9.4.

## 0.9.4 (2026-12-24)

Contents: extension details, options guide, demo in chapters.

Installation: replaces 0.9.3.

### New

- **Extension details.** Before: in **Extensions > Manage Extensions** SVNAssist had no icon and its description was only in Italian. Now: it has an icon, a description in English, the licence and links to the website and to the changes in each version.
- **Options guide.** A web page explains the options that are off at first, the features found in the menus and all the settings: [Options and hidden features](https://pignaboyz.github.io/SVNAssist/options.html).
- **Demo in the browser.** It is divided into 6 chapters and includes update with AI summary, merge with text and tree conflicts, Azure DevOps, branches, shelve and cleanup: [open the demo](https://pignaboyz.github.io/SVNAssist/demo/svnassist-demo.html).

## 0.9.3 (2026-12-24)

Contents: restoring lines from the diff, SVN menu in Solution Explorer, choice on merge conflicts, use without administrator rights.

Installation: replaces 0.9.2.

### New

- **SVN menu in Solution Explorer.** Right-click files, folders, projects and solutions: **Update**, **Update to revision...**, **Commit...**, **Revert...**, **Get lock...**, **Release lock**, **Cleanup**; on new files **Add to ignore list**.
- **Merge conflicts.** Before: the merge always stopped at the first conflict. Now: in the Log you choose between “Stop at the first” and “Apply all, resolve at the end”. The second one stops only if the remaining revisions touch files already in conflict.
- **svn included.** Before: svn had to be installed on the PC. Now: if it is missing, SVNAssist uses the included copy; if it is there, it uses the installed one.
- **Azure CLI without administrator rights.** Before: the installation asked for administrator rights. Now: Microsoft's official package is downloaded to the user folder.

### Fixes

- **Restoring lines from the diff.** Before: in the diff against BASE the arrow to restore a block did not appear. Now: it appears, works on the block or on the selected lines only, saves the file and can be undone with Ctrl+Z.
- **Line endings when restoring.** Before: restored lines could have a different line ending from the rest of the file. Now: they use the file's own.
- **Diff of projects and solutions.** Before: on `.csproj` and `.sln` the folder's diff opened. Now: the file's.
- **Folder revert from the menu.** Before: it asked for confirmation without saying which files it touched. Now: it lists them and first saves a copy of the changes (binary files excluded).
- **Overlapping operations.** Before: Solution Explorer commands could start during a merge or a commit. Now: they say that an operation is already running.
- **Tokens and keys cannot be copied.** Before: Ctrl+C and Ctrl+X in hidden fields (PAT token, API key) copied the text in the clear. Now: they do not copy it.
- **Commit after a case-only rename.** Before: it could fail. Now: it succeeds.
- **Working copy in the temporary folder.** Before: when opening a diff, files of a working copy under the Windows temporary folder could be deleted on close. Now: only the copies created by SVNAssist are deleted.

## 0.9.2 (2026-12-11)

Contents: copy of the branch and path, Windows shortcuts in text fields, Page Up and Down.

Installation: replaces 0.9.1. Pre-release for testing.

### Changes

- **Copy branch and path.** Before: the branch at the top and the working copy path could not be copied. Now: each has a copy button next to it; the right-click menu (or the Menu key, or Shift+F10) offers **Copy the branch name** and **Copy the local path of the working copy**.
- **Windows shortcuts in text fields.** Before: Home and End did not work. Now: Home, End, Ctrl+Home, Ctrl+End, Ctrl+Left and Right arrow (word jump), Ctrl+Backspace and Ctrl+Delete (delete a word), Ctrl+A, Ctrl+Z, Ctrl+Y, Ctrl+X, Ctrl+C, Ctrl+V, Ctrl+Ins, Shift+Ins and Shift+Del work; with Shift the selection extends.
- **Page Up and Page Down.** Before: they did not move the selection. Now: in the Changes list and in the Log they move by a page of rows.

## 0.9.1 (2026-12-11)

Contents: link and comment on the work item, Log and working copy fixes.

Installation: replaces 0.9.0. Pre-release for testing. The downloaded file is now named `SVNAssist-<version>.vsix`.

### New

- **Link and Comment on the work item.** Before: the link depended on one checkbox and on the options. Now: next to **Commit** there are the **Link** and **Comment** checkboxes, always there when the message has a work item, with nothing to configure; they start ticked only if the work item state is resolved or closed. They are written after the state change, and only if it succeeded.
- **Comment text.** Before: author and commit message. Now: a fixed sentence in Italian, “Specifica risolta dalla revisione rN del ramo X.” (with the work item type), replacing the previous SVNAssist comment.
- **A single revision link.** Before: revision links added by hand stayed. Now: every link to a revision of the same repository is replaced; other links stay.
- **Apply now.** Next to the work item state dropdown, a button moves the work item to the chosen state right away, without a commit.

### Fixes

- **Your own commit is no longer “to download”.** Before: after reopening Visual Studio the working copy looked behind. Now: what the working copy really has is what counts.
- **Work item state in the Log.** Before: the text overlapped. Now: fixed.
- **Current revision in the Log.** Before: it also carried a “you are here” label. Now: only the bar and the highlighted number remain.
- **Work item state dropdown.** Before: it was missing when the header was already in the message (kept or recent message) and for types with an empty list, such as “Specifica”. Now: it always appears; for those types the type's definition is read.
- **Work item dropdown.** Before: it covered the content below. Now: it pushes it down.

## 0.9.0 (2026-12-01)

Contents: rename and move with history, file changed on the server, change bars in the editor, a more compact panel.

Installation: replaces 0.8.1. Pre-release for testing.

### New

- **Rename and move keep the history.** When a versioned file or folder is renamed or moved in Visual Studio, SVNAssist records it in SVN: **Show Log** and blame of the new name keep the history.
  - If a document involved has unsaved changes, or another operation is running, nothing is recorded: in **SVN Changes** select the missing item and the new one and use **Repair move**.
  - **Repair move** also works for renames made outside Visual Studio and not committed yet.
  - After moving a folder the commit may require **SVN Update** first.
- **File also changed on the server.** In **SVN Changes** a mark shows the locally modified files that have a newer version on the server. It is refreshed by the periodic check for new revisions; it is off in lightweight mode.
- **Change bars in the editor.** On the left of the text: green for added lines, blue for changed ones, a red triangle for deleted ones, compared with the BASE version.
  - Click a bar to see the previous lines; right-click > **Revert this change (back to BASE)**.
  - They appear when SVNAssist is already running; they are off in lightweight mode and on very large files.

### Changes

- **Panel toolbar on one row.** The **Merge** button is no longer at the top: **SVN Merge…** is in the **⋯** menu.
- **Compact conflicts.** Each conflict takes one row with **Open merge editor** and **Mark as resolved**; **Resolve as** and the helper files appear when the row is opened.
- **⋯ menu.** Commands grouped in **SVN**, **View** and **Set up**. The theme is chosen in **Tools > Options > SVNAssist**.
- **Tabs.** Tabs appear only when Azure DevOps is on.
- **Log filters.** They open with the **Filters** button and stay visible while a filter is active.

## 0.8.1 (2026-11-30)

Contents: cancellable operations, blame and Show Log for lines, Azure DevOps fixes.

Installation: replaces 0.8.0.

### Changes

- **Show Log for lines: merge chain.** Before: the merged revisions appeared under the merge that had touched the lines. Now: if the last change is a merge, the chain is followed down to the first revision that changed the line without being a merge, already selected with its diff; if the line was written in the merge itself or its origin is not found, the message says so.
  - The **Show full history** button looks for all the revisions of the lines; on big files it can take minutes and is stopped with **Cancel search**.
  - The Log filter does not apply to Show Log for lines.
- **Who Changed This Line.** Before: a window opened with the result. Now: **SVN: Who Changed This Line** turns the blame on in the editor.
- **Azure DevOps branch links.** Before: all links were in the `.svnassist` file. Now: each branch has its own hidden `.svnassist-…` file; the old file is still read.
  - After a merge back the target branch also contains the files of the merged branches.
- **Partial merge.** The **SVN Partial merge…** menu entry is gone: the folder is chosen with **Only one folder…** in the **SVN Merge** picker.
- **Azure tab.** It appears only when the integration is on; it is set up from **Connect Azure DevOps…**.

### Fixes

- **Link the revision.** Before: the link to the revision was added even with the box unchecked. Now: the choice is respected.
- **Work items in merge messages.** Before: every work item link in the commit text got a link, a comment and a state change. Now: only the work items in the header at the top of the message count; a link pasted without the title line above it does not link.
- **State after commit.** Before: the chosen state was applied to all work items in the message. Now: only to the last linked one, the one it was chosen for.
- **Conflict on the links file.** Before: merging back a second branch could raise a conflict on the hidden file. Now: branches write different files.
- **Slow or unreachable Azure.** Before: the Log could stay loading for minutes. Now: the Log appears at once Azure DevOps requests time out after 15 seconds and Azure CLI sign-in after 60 at most.
- **Azure: text and choices.** Before: text typed during a search and a typed token could be lost, Enter could pick an outdated suggestion, **Prepare closing** could reopen a closed work item and sign-in requests were repeated. Now: fixed.
- **Blame can be cancelled.** Before: turning the blame off or closing the editor left the search running, and every line crossed by the caret started another one. Now: it stops, and the original author is looked up only when the caret rests on the line.
- **Blame and Show Log: repeated waits.** Before: the Log computed again the blame already done in the editor and read the whole file history for uncommitted lines. Now: the blame is reused and uncommitted lines answer at once.
- **Blame with unsaved changes.** Before: it could show the author of another line. Now: it follows the saved lines, marks changed lines and updates when the file changes on disk. Turning the blame on (also with **SVN: Who Changed This Line**) or opening the Log from the blame may save a file with unsaved changes.
- **Cancel in long operations.** Before: commit, branch or tag creation, merge preparation and preview and Log loading could not be stopped, and **Cancel** in **Branch/Tag** closed the window while the copy went on. Now: they stop; for commits and copies stopped after sending you are asked to check the Log.
- **Cancelled Update.** Before: cancelling during the count started a cleanup, and an Update started from the Log showed no **Cancel** in the Log. Now: fixed.
- **Status messages.** Before: cancellations and warnings looked like successes and disappeared after a few seconds. Now: they stay, with their button.
- **Language from the menu.** Before: the choice reverted. Now: it stays.
- **Keys and tokens.** Before: a saved API key or token could not be deleted. Now: **Delete key** and **Delete token** in the wizards.
- **Slowdowns.** Before: prerequisite checks delayed the first list of changes, and options could be saved again every time you returned to Visual Studio. Now: fixed.
- **Light theme.** Before: the Azure tabs and cards used dark theme colors. Now: they follow the theme.

## 0.8.0 (2026-11-30)

Contents: Show Log for the selected lines, blame in the editor, optional Azure DevOps, partial merge, Update to a revision from the Log, Visual Studio 2026 options.

Installation: replaces 0.7.1. Includes the changes of 0.7.2, not released separately.

### New

- **Show Log for the selected lines.** In the editor, right-click a line or a block of lines > **SVN: Show Log for Selected Lines**: the **Log** opens on the revision that last wrote those lines, with the diff reduced to the block that contains them.
  - If the line came in through a merge, the original revisions and the source branch appear under the merge. The **Include merged revisions** checkbox hides them.
  - The search shows the current step and the elapsed seconds and can be stopped with **Cancel search**. A new Show Log cancels the one still running.
  - If the selected lines are not committed yet, the Log says so.
- **Blame on demand in the editor.** The **Blame** button in the bottom bar of the editor shows, at the end of the caret line, revision, author, date, branch and message of the last change. Another click turns it off.
  - For lines that came in through a merge the original author is looked up.
  - Right-click on the blame: **Show Log of this line**, **Recompute**, **Turn off**. Right-click in the editor: **SVN: Who Changed This Line**.
- **Azure DevOps (optional).** Links commits and branches to work items. It stays off until configured.
  - Guided setup in the **SVN Changes** panel (**Connect Azure DevOps…**) with a work account through Azure CLI, Windows sign-in or a PAT token. Every failed check says how to fix it.
  - At commit: **Work item** field with the list of open work items, header and link at the top of the message, **State after commit**, **Link the revision**.
  - A branch can be linked to a work item or marked as **Release branch**; the link is kept in the hidden `.svnassist` file and goes into the next commit. When a branch is merged back completely, closing its work item is offered.
  - **Azure** tab in the panel with the state of the integration and of the current branch.
- **Partial merge.** **SVN Partial merge…** merges only a chosen folder, after a compatibility check with the source branch. The folder can also be chosen from the **SVN Merge** picker.
- **Update to a revision from the Log.** Right-click a revision of the branch: **Update working copy** to that revision, or only the file or folder of the log. With local changes a confirmation is asked.
- **Log window theme.** The **Log** window can follow the other SVNAssist windows or be always light or dark.

### Changes

- **Visual Studio 2026 options.** Before: **Tools > Options > SVNAssist** opened a page in a separate window. Now: the settings are inside the Visual Studio 2026 Options window; existing values are carried over. API keys and tokens are entered in the panel wizards.
- **Visual Studio 2022 no longer supported.** Visual Studio 2026 (18.x) is required.
- **Reading the Log.** The revision the working copy is at is marked **you are here**. Message and file list are easier to read, **Only affected paths** stays visible while scrolling and **Full-screen diff** enlarges the diff.

### Fixes

- **Commit rules in the user profile.** Before: **Generate with AI** read personal rules only from `%USERPROFILE%\.copilot\copilot-instructions.md`. Now: it also reads `%USERPROFILE%\copilot-instructions.md`, the file used by Visual Studio 2026; the same text in both files is used only once.
- **Update progress total.** Before: the total could also count the files just committed. Now: it counts only what is new on the server.

## 0.7.1 (2026-11-24)

Contents: Gemini never in Automatic, automatic refresh that follows only svn:ignore, merge editor that no longer closes the conflict on its own, rows beyond the first 300 prepared only on request.

Installation: replaces 0.7.0.

### Changes

- **Gemini only when chosen.** Before: with **AI provider for commit messages** set to `Automatic`, Gemini joined the sequence when it found a Gemini key or the `GEMINI_API_KEY` / `GOOGLE_API_KEY` variables. Now: in `Automatic` Gemini is never used; it is used only when chosen as the provider. The 0.6.0 rule is back.
- **Rows beyond the first 300 prepared only on request.** With more than 300 rows in a section of **SVN Changes**, SVNAssist prepares only the first 300 until you press **Show all (N hidden)…** or type in the **Filter files…** field; the filter always searches all files.

### Fixes

- **Changes in the Debug, Release, x64, x86, packages and artifacts folders.** Before: changes to versioned files in these folders (and to `.log`, `.user`, `.tmp`, `.cache` files) did not refresh **SVN Changes** automatically. Now: they are detected. The automatic refresh skips only the folders svn ignores (`svn:ignore`, `svn:global-ignores`, `global-ignores` in the svn configuration) and the `.svn` folder.
  - `bin`, `obj` and `.vs` are no longer skipped by default either: if they are not in `svn:ignore`, a build outside Visual Studio refreshes **SVN Changes**. To avoid it, add them to `svn:ignore`.
- **Merge editor: the conflict is no longer closed on its own.** Before: closing the Visual Studio merge editor after saving a file without conflict markers marked the conflict as resolved, even with a half-done merge. Now: a message says what is left to do and the conflict is closed only with **Mark as resolved**.

## 0.7.0 (2026-11-23)

Contents: Lightweight mode for low-spec PCs and automatic pause during builds, 300-row initial cap per section, Test key button in Options, active AI provider label, clickable working copy path, Merge button in the Changes header, Resolve as menu on conflicts, inline actions on Shelved rows, per-instance VS merge editor.

Installation: replaces 0.6.1. Tested on Visual Studio 18 (2026). Visual Studio 2022 (17.x) is declared as supported but not yet tested.

### New

- **Lightweight mode (low-spec PCs).** New option under `Tools > Options > SVNAssist > General`, off by default: disables the continuous disk watcher and automatic server revision checks.
  - With the option enabled, status refreshes when saving a file in Visual Studio, when Visual Studio regains focus (with a 5-second minimum interval), and on manual Refresh.
- **Test key in Tools > Options.** Next to the API key field for Claude API, OpenAI-compatible / GitHub Models and Gemini, a **Test key** button is now available.
  - A click saves any pasted key (encrypted for your Windows user), queries the selected provider and displays the count of available models or the returned error below the row.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/en/05-options-070.png" width="720" alt="Options view showing Test key with Gemini and Lightweight mode option">

  *Linked provider settings with Test key and General settings with Lightweight mode (low-spec PCs).*
- **Active AI provider label in the commit bar.** Next to **Generate with AI**, a button shows the active provider and model (or `Auto`). Clicking it opens the guided setup to switch provider or model.
- **Clickable working copy path in SVN Changes.** Below the header, the current working copy folder path is displayed. Clicking it opens the folder input box directly without opening the **More actions** menu; `Esc` closes it.
- **Merge button in the Changes header.** The **Merge** button now sits directly next to the branch selector in the SVN Changes header, in addition to the item under **More actions**.

### Changes

- **Conflicts panel with Resolve as menu.** Each text conflict keeps **Open merge editor** and **Mark as resolved** directly visible; **Use mine**, **Use theirs**, **Use both (mine then theirs)** and **Use both (theirs then mine)** move inside the **Resolve as** menu. With 2 or more text conflicts, bulk actions move into a single **Resolve all as** menu.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/en/01-changes-070.png" width="480" alt="SVN Changes panel with Merge button, WC path, AI label and Conflicts">

  *The SVN Changes panel with the Merge button, working copy path, AI provider label and Conflicts panel.*

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/en/02-conflitti-menu.png" width="480" alt="Resolve as menu showing the four per-file resolution options">

  *The Resolve as menu showing the four resolution options per file.*
- **Inline actions on Shelved rows.** Each row inside **Shelved (n)** displays direct icon buttons for **Unshelve** and **Delete**, while keeping the full right-click menu.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/en/03-shelved-inline.png" width="480" alt="Expanded Shelved section with inline Unshelve and Delete buttons">

  *The expanded Shelved (1) section showing inline buttons to apply or delete the shelve.*
- **Merge view header in the Log.** Title, revision count, hint text and **Preview**, **Merge all**, **Merge selected (n)** and **Clear selection** buttons are placed side by side across the top bar of the Merge view.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.7.0/en/04-merge-compatto.png" width="720" alt="Merge view in Log with title and action buttons arranged across the top strip">

  *The Merge view header in the Log with title, description and action buttons in the top strip.*
- **Lower workload on large solutions and during builds.**
  - **Staged**, **Changes** and **Unversioned** initially render 300 rows per section, with a **Show all (N hidden)…** button to expand the full list.
  - Automatic refresh pauses during builds and solution loading, extends quiet wait times after burst disk writes (`1.5 s` to `10 s`), and filters out NuGet `packages` folders, `TestResults` and temporary build files.
  - Hidden SVNAssist panes suspend after 5 seconds; Solution Explorer status icons update in batches of 8 projects and only when state changes.
  - Periodic remote lock checks skip server queries when no versioned files are modified.
- **Gemini included in Automatic when a key is set.** When **AI provider for commit messages** is set to `Automatic`, Gemini is tried after Copilot, Claude Code, Claude API and OpenAI-compatible whenever a Gemini API key or environment variable is configured; default model `gemini-2.5-flash`.

### Fixes

- **Merge editor with multiple Visual Studio instances open.** Before: opening conflict merge from `SVN Changes` with two or more Visual Studio windows open could open in the other window and fail to record saved changes. Now: when TortoiseMerge is not used, the merge editor opens inside the active Visual Studio instance and detects state on save and close.
- **Startup error on diff navigation shortcuts.** Before: Visual Studio startup could log an invalid-argument error for `Alt+F8` and `Shift+Alt+F8`. Now: shortcut initialization matches existing bindings even under localized scope names and eliminates the startup error.
- **Line revert at the end of a diff file.** Before: reverting the final hunk near the end of a file could exceed valid line bounds. Now: line bounds are checked before applying the revert.
- **Files outside the working copy and temporary resources.** Before: checking files outside a working copy repeated Subversion probes and shutdown could leave temporary folders or open stream readers behind. Now: verified external roots are cached and temporary folders are cleaned up on shutdown.

## 0.6.1 (2026-11-18)

Contents: Options with the modern interface, summary of incoming revisions based on the real changes, Copilot AI credits. Installs over 0.6.0.

Installation: same as 0.2.0.

### Changes

- **Options with the modern interface.** Tools > Options > SVNAssist (and the **General** link of the new Visual Studio Settings) shows the same interface as Changes and Log, in sections: AI commit messages, Models and keys, General, Shortcuts. Changes apply right away, API keys included (encrypted, never read back into the page). It is not yet the native Settings registration: the "not migrated yet" notice in Settings stays.
- **The summary of incoming revisions explains what came in.** Before: it said that files had been modified. Now: it reads the real changes of each revision (`svn diff`) and says, naming the author, what changes in the behavior of the code, for example "Andrea removed the bottleneck from the message queue". No more lists of files. With many revisions the summary says how many it is based on.
  - The AI now receives log messages and the changes (diff) of the revisions; for sensitive files (`.env`, keys, certificates) only the name. The text under the summary and the option description say so.
- **GitHub Copilot AI credits.** With **Show model and cost in the generated message** the Copilot status line shows model, tokens and AI credits spent (the ones you see on GitHub), for example "gpt-6-luna · 1,200 tokens in / 300 out · 0.25 AI credits". If Copilot does not report them nothing is written, never zero; if it reports them only for some calls it writes "≥ … (partial)".

### Fixes

- **Options choices no longer go back to Automatic.** Before: changing the interface language after saving could send provider, commit language and theme back to Automatic. Now: the choice stays.

## 0.6.0 (2026-11-18)

Contents: AI explanation of incoming revisions before SVN Update (option), AI model and usage in one readable line, Gemini as an AI provider, Open this revision's file in the editor, Copy repository path, confirmation on the diff Undo button.

Installation: same as 0.2.0.

### New

- **Explanation of incoming revisions before SVN Update.** With the option **Explain incoming revisions before SVN Update** (Tools > Options > Commit message AI, off by default) SVN Update first shows the revisions about to come in: author, date, message and touched files (A/M/D). Then you can choose **Update now** or **Cancel**.
  - The **Generate AI summary** button (then **Regenerate**) asks the AI to explain in plain words what changes and what the risks are. It runs only on click: if you don't press it, the AI is never called.
  - The summary uses the commit message language chosen in Changes.
  - Under the summary you see the model used (the commit one) and how much it consumed.
  - Only log messages and file names are sent to the AI, never file contents. With many revisions the summary says how many it is based on.
  - **Update now** and **Cancel** stay enabled while the summary is being prepared and stop it.
  - With the option off, SVN Update starts right away as before. It applies to the Changes command, not to Update from Solution Explorer or to merge.
- **Gemini as an AI provider.** Chosen in the wizard and in Tools > Options, with a Google AI Studio key. The model list comes from Google. "Automatic" never picks it by itself, so the shared key doesn't go to Google by mistake.
- **Open this revision's file in the editor.** In the Log, from the revision menu (if it touches a single file) or from the right-click on the file row, opens the file as it was in that revision, read-only and with language colors. If the file is deleted it opens the previous version. Binary files don't open and a message says so.
- **Copy repository path.** In the Log menu, copies `path@rN` of the revision's files, one per line.

### Changes

- **AI model and usage in one readable line.** With **Show model and cost in the generated message** the status line reads for example "Sonnet 5.5 · 1,240 tokens in / 310 out · ≈ $0.04". With Claude Code the cost is shown too; with Claude API and OpenAI-compatible only tokens.
- **Undo in the diff asks for confirmation.** The Undo button next to a diff block asks for confirmation before restoring the block to the BASE version.
- **MessagePack security warnings fixed.** The backend uses an updated version.

## 0.5.0 (2026-11-18)

Contents: Branch/Tag, Create Patch, Apply Patch, Shelve, server checks at commit, locks by other users, conflict resolution by group, list of AI models from the provider, AI sign-in to redo with a button, model and cost in the generated message (option), Merge from folder, Merge applied one revision at a time.

Installation: same as 0.2.0. Tested on Visual Studio 18 (2026). Visual Studio 2022 (17.x) is declared as supported but not tested.

### New

- **SVN Branch/Tag...** Creates a branch or a tag on the server from HEAD of the current branch, from a revision or from the working copy (with the local changes). It opens from the SVNAssist menu, from "More actions" in Changes and from the Switch selector.
  - The log message is pre-filled.
  - The option **Switch to the new branch right away** runs the switch after creation.
  - The name is checked. If it already exists, an error appears and the dialog stays open.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/en/01-branch-tag.png" width="560" alt="SVN Branch/Tag dialog">

  *The SVN Branch/Tag dialog.*
- **Repository layout detected automatically.** If the URL does not match the layout set in the Options, SVNAssist recognizes the trunk/main, branches/branch and tags/tag folders. The detected layout is used by Switch, Merge, Branch/Tag and the branch label.
- **Create Patch... and Apply Patch...**
  - Create Patch saves the changes of a section, a file or a selection to a .patch file. It also includes unversioned files, as new files. Binary files and empty files are not included in the patch and are reported.
  - Apply Patch shows a preview with the files touched, the rejects and the conflicts, and applies the patch after confirmation.
  - Patches use relative paths and can also be applied to another working copy.
- **Shelve... / Unshelve.** Sets the changes aside, like git stash.
  - Asks for a name and the option **Keep the changes in the working copy**.
  - The **Shelved (n)** section in Changes lists the saved sets. The menu has Unshelve, Apply and keep, Save as .patch and Delete.
  - Binary files and empty files stay where they are; the warning before proceeding gives the reason for each file: (empty), (binary) or (open in another program).

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/en/02-shelve.png" width="560" alt="Shelve dialog">

  *The Shelve dialog, opened from the right-click menu on a file.*
- **Backup before mass reverts.** Before Revert everything and Undo merge, the local changes are saved in a hidden folder of the working copy, which does not appear among the unversioned files.
  - After the operation the **Restore changes** button reapplies them.
  - The backup is deleted after the restore or at the next operation. Backups older than 7 days or over 200 MB are deleted at startup.
  - If there is not enough disk space, SVNAssist asks whether to proceed without a backup.
- **Server check at commit.** Before the commit SVNAssist checks whether there are revisions from other users on the branch. In that case it warns that the working copy does not contain them and offers SVN Update. If the commit happens anyway, after the commit a warning and the **SVN Update now** button appear; the revision indicator stays orange.
- **Warning on conflict markers.** At commit, if a file contains conflict markers (even indented), a warning appears asking for confirmation.
- **Locks by other users.** In Changes a lock with "Locked by <user>" marks the files locked by others; the tooltip shows the date and the comment. It is updated by the periodic check for new revisions.
- **Use mine for all / Use theirs for all.** Resolve the text conflicts together, with confirmation and a list of files. Tree and property conflicts are excluded.
- **Use both.** In the resolution of a text conflict, merges the two versions: mine followed by theirs, or theirs followed by mine. Also available for all conflicts.
- **Mark as resolved on the open file.** When a conflicted file is open in Visual Studio, a bar above the document offers Mark as resolved, Use mine, Use theirs, Use both and Open merge editor.
- **Right-click menu.** In the Conflicts panel of Changes and in the Log, right-click on the selected rows opens a menu of actions (also with Shift+F10 or the Menu key). For conflicts it includes Open file and Copy path. The Changes row menu also includes opening the file in File Explorer.
- **AI models from the provider.** The model selection shows the list returned by the provider, without "recommended" entries.
  - **Refresh list** rereads the list; otherwise it is reread after 24 hours.
  - **Other…** lets you type the name of a model that is not in the list.
  - The list always comes from the connected provider: SVNAssist has no model lists of its own. If the provider is not connected or does not answer, the list shows "Not connected" with a prompt to connect it. With Claude Code (subscription) the list needs an Anthropic API key. In Tools > Options the model is a text field.
  - With GitHub Copilot the estimated cost per commit (premium multiplier), the default model, the model used and the connected account are shown.
  - If the model does not respond, the error reports the reason given by the provider and suggests an action.
  - **Sign in again.** If generation fails because the provider sign-in has expired or is missing (expired session, not connected, invalid key), the **Sign in again** button appears next to the error. It opens the setup on the Sign-in step: with GitHub Copilot and Claude Code it starts the login in a terminal right away, with an API key it lets you paste a new one. At the end, Finish regenerates the message.
  - **Show model and cost in the generated message.** Option in Tools > Options > SVNAssist > Commit message AI, off by default. When on, the status line after Generate with AI shows the model used and the cost declared by the provider (with GitHub Copilot, premium requests). If the provider does not declare a valid cost, "cost not available" appears: SVNAssist never estimates a cost. With the option off, only Copilot shows the model used.

  <img src="https://raw.githubusercontent.com/PignaBoyz/SVNAssist/main/docs/release-notes/img/0.5.0/en/03-modelli-ai.png" width="560" alt="Model step of the AI setup">

  *The Model step of the setup: the list comes from the provider.*
- **Merge from a folder.** SVN Merge... from a folder in Solution Explorer works only on that subtree. A verdict shows whether the folder is Compatible with the merge or whether the merge is not possible.
- **Files of each revision.** In the selection of the revisions to merge, below the table a list of the files involved appears (A, M, D). A click on a file opens the diff of that revision.
- **Merge preview by revision.** The preview is grouped by revision, with the files of each one. Files with a predicted conflict are marked with a red C and with the number of possible conflicts.
- **Show Log: changed paths.** For the selected revision, the Log lists the changed paths with the counts by action. The option **Only affected paths** hides the paths outside the file or folder from which the Log was opened.
- **Merge with pending changes.** The merge is no longer blocked by uncommitted changes. A warning appears with the number of changed items and the files in common with the merge. Before the merge the changes are copied to a safety folder. Undo merge restores the pending changes as well as undoing the merge. After the merge commit the copy is deleted.
- **Merge applied one revision at a time.** The merge proceeds with the progress "revision N of TOT (rNNNNN)". If a revision conflicts, the merge stops.
  - The message states what has been applied, what remains and what to do: resolve the conflicts, mark them as resolved, choose Continue merge. The merge does not need to be redone.
  - **Continue merge** applies only the remaining revisions.
  - The state is saved to disk: the merge can be resumed after restarting Visual Studio.
  - The "Merge interrupted" banner in Changes and in the Log shows applied, remaining and steps to take, with the buttons Continue merge, Undo merge and Discard state.
- **Progress with percentage.** Switch, Update and Update to revision show a bar with percentage and "N of about M items" when the total can be determined (maximum wait of 10 seconds). Otherwise the indeterminate bar remains.
- **Update to revision with progress window** and a Cancel button.
- **More complete status.** Changes recognizes property conflicts, obstructed items, incomplete items and tree conflicts.
- **AI limits per provider.** The length of the diff sent and of the response depend on the provider, instead of a single limit applied to all.

### Changes

- **Update to revision.** The list shows only the revisions of the current branch.
- **Mark as resolved.** If the file is identical to the base version (for example because the choice was removed in the merge editor), SVNAssist warns before proceeding.
- **Merge.** Revisions are read without the list of files, in parallel and cached. The timing of each phase is written to the SVNAssist log. The effect on merge time has not been measured.

### Fixes

- **Recent.** Before: clicking an entry in Recent did not select or write the text; it appeared only after pressing another button. Now: the chosen text appears in the field immediately.
- **Merge progress.** Before: it appeared twice, in the Changes window and in the Log tab. Now: the full window is shown only in the view from which the operation starts; in the other one a strip appears that does not block.
- **Progress while idle.** Before: the progress window showed "0 items" before the start. Now: it shows a text indicating the wait.
- **Merge stopped by a conflict.** Before: the error appeared several times and Changes did not refresh. Now: Changes shows the Conflicts section and only one message appears.
- **Update to revision.** Before: choosing a revision earlier than the creation of the branch gave an error. Now: the list contains only the revisions of the branch.
- **Create Patch with files open in other programs.** Before: if the selected unversioned items included a file open exclusively (for example in the Visual Studio .vs folder), the patch was not created ("The process cannot access the file"). Now: the .vs folder is not part of the patch and a file open in another program is reported among the excluded ones.
- **Conflict warning after a merge.** Before: after resolving the conflicts in Changes, the merge result kept showing "N in conflict". Now: the number follows the real state of the working copy and the warning disappears when no conflicts remain.
- **Login from the terminal.** Before: the terminal opened by Sign in (for example for Claude Code) closed immediately. Now: it stays open.

## 0.4.0 (2026-11-15)

Contents: Solution Explorer (status icons, SVN Add, Show Log), Show Log options, multiple selection in Changes, Cleanup with options, progress window with Cancel, recovery of an interrupted switch. Includes the changes of 0.3.2, which was not released separately.

Installation: same as 0.2.0.

### New

- **Multiple selection in Changes.** Ctrl+click adds or removes an item, Shift+click selects a range (also across sections). From the keyboard: Shift+arrows, Ctrl+Space, Ctrl+A. Right-click shows the actions valid for the whole selection, with the count. Space and Delete apply to all selected items.
- **Delete on folders.** A versioned folder is deleted with svn delete (still to be committed); an unversioned one goes to the Recycle Bin. The confirmation lists the items.
- **AI: Shorter and More detailed.** The commit message menu has these two entries in addition to Generate.
- **Show Log: Stop on copy/rename.** The option is off by default: the Log shows the full history beyond copies and renames.
- **Show Log: Include merged revisions.** Revisions brought in by a merge are nested under the merge; a reverse merge is marked.
- **Show Log: diff of the files of a revision.** A click on a file of a revision opens the diff of that revision, also for merged revisions. The options can be changed while the Log is open and the Log reloads.
- **SVN status icons in Solution Explorer.** Normal, modified, added, unversioned, conflict, deleted. They are on by default and can be turned off in Options. SVNAssist registers as a source control provider only for solutions inside an SVN working copy.
- **Solution Explorer menu.**
  - **Show Log** for files, folders and projects.
  - **SVN Add** for unversioned items, also with multiple selection.
  - **Check for Modifications** for modified files: opens the Visual Studio diff against BASE.
- **Warning before Switch.** If the working copy has changes, a warning appears with the counts by type and three choices: Continue anyway, Open Cleanup, Cancel.
- **Cleanup with options.** From every starting point: Break locks, Fix timestamps, Vacuum pristines, Include externals. The destructive options (Delete unversioned, Delete ignored, Revert) are in red and ask for confirmation.
  - Delete unversioned and Delete ignored always skip the .vs folder and the files kept open by Visual Studio or by debugging. The summary shows "Deleted N, skipped M in use".
  - With svn versions earlier than 1.9, the options beyond the simple cleanup are disabled.
- **Progress window** for Switch, Update and Merge. It shows the current phase, the svn lines in sequence and the highlighted conflicts. The final summary has the **Open the conflicts** button. The progress has no percentage: indeterminate bar and counter.
- **Cancel in Switch, Update and Merge.**
  - Switch or update cancelled: runs a cleanup, warns that the working copy may be half-done and offers Cleanup..., Complete switch or Go back to before the switch (for update, Retry update).
  - Merge cancelled: offers to revert the merge changes (with confirmation) or Leave as is.
- **Go back to before the switch.** Restores the URL and the starting revision, saved before the switch. The local changes remain.
- **Prerequisites without restarting the PC.** After installing svn, .NET or the command line AI tools, SVNAssist reads the updated PATH again. If a program is present but does not start, the message asks to restart Visual Studio.

### Changes

- **.vs folder.** It stays among the unversioned items, so it can be ignored, but it does not make the working copy modified. Commit All and the Switch warning do not consider it.
- **Commit All with new files.** If there are unversioned files, it asks "Add them to the commit?" with the choices: Yes, add and commit; No, versioned files only; Cancel. The question also appears when there are only new files. Commit Staged does not change.
- **Show Log.** The list starts from HEAD, as in TortoiseSVN.
- **Switch errors.** Multi-line errors are shown in full and can be copied.

### Fixes

- **Show Log after a commit.** Before: the commit just made did not appear without an update. Now: it appears immediately.
- **"Incomplete switch".** Before: the entry remained even when the working copy was consistent. Now: it is removed automatically if the URL is the starting or destination one and there are no switched or incomplete folders and no locks.
- **Switch interrupted by E155009** (included in 0.3.2). Before: svn stopped halfway when a folder was held open (by Visual Studio, by the designer or by an antivirus); the error appeared on a truncated line, the header showed the old branch, the selector marked the new one as "(current)" and refused to repeat the switch. Now:
  - SVNAssist runs cleanup, waits 2 seconds and repeats the switch once.
  - If the switch remains halfway, the error says so and advises not to use Revert. The **Complete switch** button runs cleanup and the same switch.
  - The header shows "branch (incomplete switch)" and the selector shows the destination as "(incomplete switch)". The state remains after Visual Studio is closed.
  - A failed switch that does not touch the working copy (wrong URL, credentials) remains a normal error.
  - The E155009 error offers Run Cleanup also outside the switch.
- **Single-line errors.** Before: long errors appeared truncated on one line. Now: they wrap in the bottom bar.

## 0.3.1 (2026-11-12)

Contents: fixes to Cancel lines, check for new revisions and log files. It installs over 0.3.0.

Installation: same as 0.2.0.

### Changes

- **Host log.** The log is written to the SVNAssist log folder, one file per day. Several Visual Studio instances can write to it at the same time. The old log file is no longer used.
- **Diagnostics for the Cancel button in the diff.** The log records the roles of the view, whether the viewer was found, the number of differences and the number of buttons created.

### Fixes

- **Ctrl+Z after Cancel lines.** Before: Ctrl+Z did not undo the operation if the file was open. Now: if the file is open (editor or diff), the change is applied to the buffer as a single undoable operation and then saved. If the file is not open, it is written to disk as before.
- **Checking for new revisions.** Before: it also ran with Visual Studio in the background. Now: it does not run in the background; when the window returns to the foreground it checks immediately whether the last check is older than the interval.

Known limitations:

- A file open only as a panel of a diff, without its own editor window, is still rewritten on disk: Ctrl+Z does not undo it.
- With unsaved changes, the "next / previous change" lines may move.

## 0.3.0 (2026-11-12)

Contents: Switch, Merge from a branch, conflict resolution, Cancel lines in the diff, revision indicator, Recent, Generate with AI on all changes.

Installation: same as 0.2.0. If 0.2.0 is installed, it is updated. svn client 1.8 or later.

### New

- **Switch.** The current branch is always visible in SVN Changes. **Switch...** opens from Changes or from Extensions > SVNAssist.
  - The selector shows the recently used items and has a search.
  - The extended view, for repositories with hundreds of branches and tags, has filters by name, type, author and period, and sorting by name, date, revision or author.
  - The repository layout (trunk/branches/tags) can be configured, including with the project at the root or in a subfolder.
- **SVN Merge...** Choose the branch. The Log opens as a document with only the revisions to merge.
  - **Preview** runs a simulation without modifying files.
  - **Merge all** and **Merge selected** (cherry-pick).
  - If the working copy has changes or mixed revisions, a message explains it and offers **SVN Revert everything…** and **SVN Update now**.
  - **Undo merge** from the banner, with confirmation and a list of files.
  - The message in the style of TortoiseSVN ("Merged revision(s) 8-10 from …") is saved in Recent.
- **Conflicts.** The Conflicts panel in SVN Changes offers for each file: **Open merge editor** (Visual Studio 3-way editor), **Use mine**, **Use theirs**, **Mark as resolved**.
  - Tree conflicts are grouped, with **Mark all as resolved**.
  - The auxiliary files created by svn are placed under the conflicted file and not among the unversioned files.
- **Cancel individual lines.** A Cancel button next to each diff block, or right-click > **SVN: Revert Selected Changes** on a selection.
- **Next / previous change in the diff.** Alt+F8 and Shift+Alt+F8. The shortcuts can be changed in the options.
- **Revision indicator.** At the bottom of SVN Changes: green if the working copy is at the latest revision; orange, with "rN available — SVN Update", if others have committed. The check is read-only and runs every 5 minutes; the interval can be changed or disabled in Tools > Options.
- **Recent.** Panel with search and preview of the last 25 commit messages per repository.
- **Revert everything per section.** Right-click on Changes or on Staged offers **SVN Revert everything…**, with confirmation.
- **Generate with AI on all changes.** Large diffs are split into blocks, summarized and combined into a single message (title and a list by area), also with hundreds of files. The message follows the project's commit rules and the global ones, for example Conventional Commits.

### Changes

- The Log always opens in the document area, next to the diffs.
- Double-clicking an added or unversioned file opens the whole file.
- Result messages disappear after a few seconds; errors stay.
- The SVN submenu in Solution Explorer has been removed, because the actions are available in SVN Changes.

### Fixes

- **Generate with AI, Copilot.** Before: error "No response was returned". Now: a new attempt with a smaller request and an error message.
- **Generate with AI, OpenAI-compatible providers.** Before: error "'0' is an invalid start of a value". Now: a new attempt with a smaller request and an error message.
- **Generate with AI, format.** Before: the generated message was wrapped in a code block. Now: the code block is not added.
- **Windows restored at startup.** Before: a SVNAssist window restored by Visual Studio could show the error "Failed to find the tool window". Now: if the window cannot be created, the reason appears in the window itself.

Known limitations:

- Create branch/tag and a guided merge wizard are not present.
- On very slow repositories Switch and Merge have no progress indicator.
- Tested on Visual Studio 2026 (18.x); Visual Studio 2022 declared, not tested.

## 0.2.0 (2026-11-12)

Contents: SVN Changes panel, Log as a document, Visual Studio diff, Update to revision, Cleanup, Lock / Unlock, SVN login, AI setup wizard, themes, language.

### New

- **SVN Changes panel in Git style.** Shows the files in a tree, with the sections Staged, Changes and Unversioned. The panel has a filter and can be used from the keyboard (arrows, Space, Enter; Delete removes with confirmation). The commit button is "Commit All" if Staged is empty, otherwise "Commit Staged (n)", where n is the number of files in Staged. Each action shows a status message.
- **Log as a document.** Show Log opens as a document in the Visual Studio editor area, with a table of revisions. Filters by author, text, path and dates. For each revision the changed files are listed. Ctrl+click on two revisions compares them. The command is also available for files and folders from Solution Explorer.
- **Visual Studio diff.** Differences between the working copy, revisions and folders open in the Visual Studio viewer. TortoiseSVN is not required for the diff.
- **Update to revision, Cleanup, Lock / Unlock.**
  - "SVN Update to revision": choose the revision from a list.
  - "SVN Cleanup": Visual Studio menu command. If the working copy is locked, the Cleanup button also appears.
  - "Lock / Unlock": locks and unlocks files.
- **SVN login.** The password is asked only if the one saved in the Subversion cache is missing or expired. With Windows integrated authentication it is never asked. The cache is the same one used by TortoiseSVN.
- **AI setup wizard.** Steps: choice of the service (GitHub Copilot, Claude Code, Claude API, GitHub Models), installation of missing prerequisites, sign-in, choice of the model. It reopens from Extensions > SVNAssist > "Change AI Provider...". Prerequisites are shown in green or red and are clickable. For GitHub Models the model used is openai/gpt-4o-mini.
- **Themes.** Light, Dark, Blue or High Contrast. The change applies without restarting Visual Studio.
- **Language.** Italian or English, from Extensions > SVNAssist > Language / Lingua or from Tools > Options. "Automatic" follows the Visual Studio language. The change applies without restarting Visual Studio and covers windows, service messages, dialogs and settings. SVN command names and svn program messages do not change. The language of AI-generated commit messages is a separate setting.

### Changes

- **AI models from a drop-down menu.** The model is chosen from a drop-down (Claude, Copilot, GitHub Models). The default Claude model is Sonnet. Before: the default was Opus.
- **Prerequisites per provider.** The wizard shows only the prerequisites of the chosen service, with notes on sign-in, key and cost.
- **Saved model no longer in the list.** If the saved model no longer appears in the list, the default model is used.
- **Menu entries in English.** "Change AI Provider...", "Diff with BASE", "Show Log" and "Add to Ignore List" use standard SVN English.

### Fixes

- **Dark and Blue themes.** Before: black text on a black background. Now: the Changes and Log windows use the Visual Studio colors.
- **Generate with AI.**
  - Errors and cancellations. Before: "OK" was shown with no message. Now: the reason appears in the status bar.
  - Sign-in. Before: after the popup was closed once, nothing opened anymore. Now: the popup appears again at each attempt.
  - AI not configured. It suggests signing in from the terminal (with GitHub CLI or Claude Code), or a token as an alternative.
  - Added, deleted, empty or binary files appear in the generated commit message.
  - With many modified files the generation works, because the diff is compacted.
  - Follows the commit rules defined in the project instructions for GitHub Copilot and in the personal ones for Copilot.
- **Select all.** Before: it also selected unversioned files in the build folders (bin, obj). Now: it selects only the Changes section.
- **Working Copy Path.** The path set in Working Copy Path takes precedence over automatic detection, including in the Log.
- **Operation already in progress.** Before: a second click did nothing. Now: it shows "Operation in progress...".
- **Right-click menu.** The entries update when the state of a file changes.

## Version 0.1.0

Version 0.1.0 is deprecated and replaced by 0.2.0: uninstall it and install 0.2.0. It has no section of its own.

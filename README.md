# FlowCopy

**100% Free & Open Source** · [MIT License](LICENSE) · [Developer guide](#work-on-flowcopy)

A portable file transfer app for Windows. Copy or move a folder tree, choose what happens when names collide, and review skipped files without interrupting the rest of the batch.

[Website](https://abdullahalmaksud.github.io/FlowCopy/) · [Download FlowCopy for Windows x64](https://github.com/AbdullahAlMaksud/FlowCopy/releases/latest/download/FlowCopy.exe) · [Releases and checksums](https://github.com/AbdullahAlMaksud/FlowCopy/releases) · [Contributing](CONTRIBUTING.md) · [বাংলা নির্দেশিকা](FlowCopy-BN.md)

![FlowCopy showing the copy and move controls, file drop area and destination settings](docs/flowcopy.png)

## Get started

1. Save **FlowCopy.exe** in a stable location. No installer or separate font setup is required. The executable is unsigned.
2. Select **Copy** or **Move**, then drop files or folders into the window. You can also use **Files**, **Folder**, or **Paste**.
3. Choose an existing destination folder. Copying `C:\Projects` to `D:\Backup` creates `D:\Backup\Projects`. Folders with the same name merge.
4. Choose how to handle matching files. **Skip existing** is the default. **Keep both** adds a number to the new filename. **Replace existing** asks for confirmation before the batch starts.
5. Start the transfer. You can pause, resume or cancel. Cancellation leaves completed transfers in place. Review the report before closing the window.

Select **Compact view** during a copy or move to see the source, destination, progress, elapsed time and speed in a small window. Hover over a shortened path to see the full path. Select **Expand** to return to the graph and detailed counts without interrupting the transfer.

![Compact view with transfer progress and controls](docs/assets/mini.png)

The interface starts in English. Select **বাংলা** to switch to Bengali, or **English** to switch back. FlowCopy remembers the choice for your Windows account.

## Transfer behavior

- Six parallel workers by default, configurable from one to 24. Try fewer workers for mechanical drives or a slow USB device.
- Same-volume moves use a rename when possible. A folder moved as a single operation counts as one folder, without scanning every file inside.
- Copies are staged at the destination before final placement. Optional SHA-256 verification checks the primary file data. Cross-volume moves always verify the copy before attempting to remove the source.
- The report keeps up to 1,000 issues for the current session. A skipped file stays at the source. If a move cannot remove an original, check both folders before retrying.

![Example transfer progress with a live speed graph and file counts](docs/transfer.png)

## Optional Explorer integration

Open **Explorer** in the app to enable file paste with **Ctrl + V**, the **Paste with FlowCopy** folder background menu, or tray startup. On Windows 11 the menu may appear under **Show more options**.

Use **Ctrl + C** to copy or **Ctrl + X** to move. In the destination folder’s file list, press **Ctrl + V** or right-click and select **Paste with FlowCopy**. The transfer starts immediately in compact view. Existing files are skipped, leaving those originals in place. If the shortcut cannot identify the folder, choose the destination manually. To change options before starting, paste inside the FlowCopy window.

The shortcut is active while FlowCopy is running and a supported Explorer file list has focus with files on the clipboard. The normal Explorer toolbar, other applications and Explorer drag-and-drop keep their standard behavior. If a shortcut is unavailable, use the context menu or paste in FlowCopy.

With shortcut integration enabled, closing the window keeps FlowCopy in the tray. To relocate or remove the program, turn off the Explorer options first, save, then exit.

## Requirements and scope

Windows 10 or 11 x64 with .NET Framework 4.8 or later. Designed for ordinary files and directories. Links, junctions and cloud placeholders are not followed during traversal. Avoid changing the source or destination during a transfer. A file content check does not validate ACLs, alternate streams, encryption or other special metadata. Keep a separate backup for important data.

## Work on FlowCopy

### Set up a working copy

For app development, use Windows 10 or 11 x64, Git, Windows PowerShell and .NET Framework 4.8 with WPF. The build script uses the 64-bit .NET Framework C# compiler. You can edit the code in any text editor. Website-only changes can be made on any platform.

[Fork FlowCopy](https://github.com/AbdullahAlMaksud/FlowCopy/fork) on GitHub. Replace `YOUR-USERNAME` with your GitHub username and choose a branch name for your change.

```powershell
git clone https://github.com/YOUR-USERNAME/FlowCopy.git
Set-Location FlowCopy
git remote add upstream https://github.com/AbdullahAlMaksud/FlowCopy.git
git fetch upstream
git switch --no-track -c fix/report-wrapping upstream/main
```

### Find the code

| To change | Start here |
| --- | --- |
| Copy, move, conflicts, verification and cancellation | [Engine.cs](Engine.cs) and [Tests.cs](Tests.cs) |
| Window layout, controls and translations | [Window.xaml](Window.xaml) and [App.cs](App.cs) |
| Explorer shortcuts and integration | [Explorer.cs](Explorer.cs) |
| Landing page, styling and language switch | [docs/index.html](docs/index.html), [docs/style.css](docs/style.css) and [docs/app.js](docs/app.js) |

### Build and test

From the repository root, run the following in Windows PowerShell. Run the tests once before editing and again after changing the app.

```powershell
.\build.ps1
.\test.ps1
.\FlowCopy.exe
```

The build writes `FlowCopy.exe` in the repository root. Exit the app, including its tray icon, before rebuilding. If Windows blocks local scripts and your policy permits them, review [build.ps1](build.ps1) and [test.ps1](test.ps1), then run each in a separate PowerShell process.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\test.ps1
```

The tests create disposable files under `work`. They cover 3,000 small files, empty folders, conflicting names, locked files, verification, cancellation and long paths. A successful run ends with `PASS long path`. The copy-and-delete test simulates a cross-volume move on one drive. For manual tests, use sample data and check that skipped and failed moves keep the originals.

For UI work, run `.\build.ps1 -Preview` to render sample PNGs in the repository root. Check the compact layout and both languages. Keep English and Bengali text in sync.

### Preview the website

GitHub Pages serves [docs/](docs/) from the `main` branch. There is no build step. With Python 3.7 or later installed, run this command from the repository root and open [the local preview](http://127.0.0.1:8000/).

```powershell
python -m http.server 8000 --bind 127.0.0.1 --directory docs
```

Keep asset paths relative so the site works under `/FlowCopy/`. Test both languages on desktop and mobile. Check the transfer demo, screenshot viewer, download and checksum links. Press **Ctrl+C** to stop the server.

### Submit a change

1. Search [issues](https://github.com/AbdullahAlMaksud/FlowCopy/issues) and discuss larger changes before starting. For bugs, include steps to reproduce with sample data.
2. Keep the branch focused on one change. Add a regression test for a bug when practical. Review `git status` and `git diff` for generated files, personal paths or secrets.
3. Stage only the files you edited. For example, for a change to the report layout, run the following commands.

   ```powershell
   git add -- Window.xaml App.cs
   git diff --cached
   git commit -m "Wrap long paths in the transfer report"
   git push -u origin HEAD
   ```

4. Open a [pull request](https://github.com/AbdullahAlMaksud/FlowCopy/compare) from your branch to `AbdullahAlMaksud/FlowCopy:main`. Link the issue, explain the change and list what you tested. Include English and Bengali screenshots for UI changes. See [CONTRIBUTING.md](CONTRIBUTING.md) for more detail.

## Typography

FlowCopy uses the Windows Segoe UI sans serif for English and [Noto Serif Bengali 3.000](https://github.com/notofonts/bengali/releases/tag/NotoSerifBengali-v3.000) for Bengali. Bengali typefaces are embedded under the [SIL Open Font License 1.1](fonts/OFL.txt). You can use both scripts in the same filename without installing extra fonts.

[Preview the Bengali interface](docs/bangla.png)

## License

FlowCopy is available under the [MIT License](LICENSE). Keep the copyright and permission notice with copies or substantial portions of the software. The bundled [Noto Serif Bengali](fonts/OFL.txt) and [Inter](docs/assets/Inter-LICENSE.txt) fonts retain their own SIL Open Font License notices.

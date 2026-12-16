# FlowCopy

A portable file transfer app for Windows. Copy or move a folder tree, choose what happens when names collide, and review skipped files without interrupting the rest of the batch.

[Website](https://abdullahalmaksud.github.io/FlowCopy/) · [Download FlowCopy for Windows x64](https://github.com/AbdullahAlMaksud/FlowCopy/releases/latest/download/FlowCopy.exe) · [Releases and checksums](https://github.com/AbdullahAlMaksud/FlowCopy/releases) · [Contributing](CONTRIBUTING.md) · [বাংলা নির্দেশিকা](FlowCopy-BN.md)

![FlowCopy showing the copy and move controls, file drop area and destination settings](docs/flowcopy.png)

## Get started

1. Save **FlowCopy.exe** in a stable location. No installer or separate font setup is required. The executable is unsigned.
2. Select **Copy** or **Move**, then drop files or folders into the window. You can also use **Files**, **Folder**, or **Paste**.
3. Choose an existing destination folder. Copying `C:\Projects` to `D:\Backup` creates `D:\Backup\Projects`. Folders with the same name merge.
4. Choose how to handle matching files. **Skip existing** is the default. **Keep both** adds a number to the new filename. **Replace existing** asks for confirmation before the batch starts.
5. Start the transfer. You can pause, resume or cancel. Cancellation leaves completed transfers in place. Review the report before closing the window.

The interface starts in English. Select **বাংলা** to switch to Bengali, or **English** to switch back. FlowCopy remembers the choice for your Windows account.

## Transfer behavior

- Six parallel workers by default, configurable from one to 24. Try fewer workers for mechanical drives or a slow USB device.
- Same-volume moves use a rename when possible. A folder moved as a single operation counts as one folder, without scanning every file inside.
- Copies are staged at the destination before final placement. Optional SHA-256 verification checks the primary file data. Cross-volume moves always verify the copy before attempting to remove the source.
- The report keeps up to 1,000 issues for the current session. A skipped file stays at the source. If a move cannot remove an original, check both folders before retrying.

![Example transfer progress with a live speed graph and file counts](docs/transfer.png)

## Optional Explorer integration

Open **Explorer** in the app to enable file paste with **Ctrl + V**, the **Paste with FlowCopy** folder background menu, or tray startup. On Windows 11 the menu may appear under **Show more options**.

The shortcut is active while FlowCopy is running and a supported Explorer file list has focus with files on the clipboard. Check the destination before starting. The normal Explorer toolbar, other applications and Explorer drag-and-drop keep their standard behavior. If a shortcut is unavailable, use the context menu or paste in FlowCopy.

With shortcut integration enabled, closing the window keeps FlowCopy in the tray. To relocate or remove the program, turn off the Explorer options first, save, then exit.

## Requirements and scope

Windows 10 or 11 x64 with .NET Framework 4.8 or later. Designed for ordinary files and directories. Links, junctions and cloud placeholders are not followed during traversal. Avoid changing the source or destination during a transfer. A file content check does not validate ACLs, alternate streams, encryption or other special metadata. Keep a separate backup for important data.

## Build and test

From the repository root in PowerShell on Windows, with the .NET Framework 4.8 compiler available, run

```powershell
.\build.ps1
.\test.ps1
```

The build writes `FlowCopy.exe` in the repository root. The tests create temporary data under `work` and check copying, conflict handling, moves, verification, cancellation and long paths. The copy-and-delete move path is exercised on a single drive. Use `.\build.ps1 -Preview` for local interface previews.

## Typography

FlowCopy uses the Windows Segoe UI sans serif for English and [Noto Serif Bengali 3.000](https://github.com/notofonts/bengali/releases/tag/NotoSerifBengali-v3.000) for Bengali. Bengali typefaces are embedded under the [SIL Open Font License 1.1](fonts/OFL.txt). You can use both scripts in the same filename without installing extra fonts.

[Preview the Bengali interface](docs/bangla.png)

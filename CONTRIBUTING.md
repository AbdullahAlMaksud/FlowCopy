# Contributing to FlowCopy

Thanks for helping improve the Windows app, the Bengali translation or the [website](https://abdullahalmaksud.github.io/FlowCopy/).

## Report a problem

Search [existing issues](https://github.com/AbdullahAlMaksud/FlowCopy/issues) first. For a new report, include the FlowCopy version, Windows version, drive types, copy or move mode, conflict setting, steps to reproduce, expected result and actual result. For a website problem, mention your browser, language and screen size.

Use sample files and redact private paths, identifying details and credentials. Avoid posting sensitive data or an entire transfer report. If an issue might cause data loss, stop using valuable files to reproduce it.

## Propose a change

1. Discuss large changes in an issue before implementation. Explain the problem and what a successful result looks like.
2. Fork the repository, clone your fork and create a branch from the current `main`, for example `git switch -c fix/report-wrapping`.
3. Keep the patch focused. Update both English and Bengali strings for user-facing changes. Preserve the bundled font licenses.
4. Test the affected flow and include regression coverage where practical. Describe any checks you could not run.
5. Push your branch to your fork, then open a pull request against [FlowCopy main](https://github.com/AbdullahAlMaksud/FlowCopy/compare). Link related issues, describe the change and test results, and attach English and Bengali screenshots for UI changes. Leave generated binaries, credentials, local paths and test data out of your commits.

## Windows development

Use Windows x64 with .NET Framework 4.8 and PowerShell. From the repository root, run

```powershell
.\build.ps1
.\test.ps1
.\build.ps1 -Preview
```

The preview command renders interface examples in the repository root. Check both the default size and the compact layout. The test script creates disposable files in `work`. Keep an independent backup of any data you care about.

For transfer changes, exercise empty directories, deep paths, locked files, conflicts, pause and cancellation. Verify that failed or skipped moves preserve originals. The automated copy-and-delete test simulates a cross-volume move. If you test across actual drives, mention that separately.

## Website and documentation

The GitHub Pages source is `main/docs`. The site uses HTML, CSS and JavaScript without a build step. Serve `docs` with a local static server, for example `npx --yes serve docs`. Check mobile and desktop sizes, keyboard navigation, language switching, the transfer simulation, the screenshot viewer and release links. Keep links relative so the site works at `/FlowCopy/`.

Update the version label, executable URLs and checksum link together when publishing a new release. The download and checksum should refer to the same tag. Keep `docs/flowcopy.png`, `docs/transfer.png` and `docs/bangla.png` available for the project guides.

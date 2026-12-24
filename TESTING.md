# QR Drop release checks

Use non-sensitive test files and a trusted local network. Run these checks on a new build before publishing.

| Check | Expected result |
| --- | --- |
| Run build.cmd in a clean source folder | The build returns exit code 0 and creates QRDrop.exe. |
| Toggle language and theme, then restart | Both preferences persist. Button labels fit in both languages. |
| Share a PNG, an MP4 and an empty file | A single link lists three downloads. Original names and bytes match. |
| Change language while sharing and refresh the phone page | The URL stays valid and the new language appears. |
| Stop sharing and reopen the same URL | The old link cannot download files. |
| Compress a portrait clip with sound at each preset | Output remains portrait and plays audio. The original stays unchanged. |
| Compress a silent landscape video | The output plays without requiring an audio stream. |
| Cancel an active job | No completed MP4 appears. The original remains intact. |
| Try an existing output filename | Saving is refused without replacing the file. |
| Choose Compress + QR | The new page offers the saved MP4. Its downloaded bytes match that copy. |
| Choose Compress only without a network | A local copy is saved without a QR session. |
| Launch without FFmpeg on PATH | Original sharing works and compression explains the missing dependency. |

To compare downloaded files on Windows, run `Get-FileHash` for each copy. Compare a compressed download with its saved MP4, since the original has different bytes.


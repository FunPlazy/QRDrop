# QR Drop

**Send files from Windows to your phone with a QR code.** Keep the original file or make a smaller MP4 before sharing. Your phone only needs a camera and a browser.

[Русская версия](README.ru.md) · [Compression presets](#compress-a-video) · [Troubleshooting](#if-the-page-times-out) · [Build](#build-from-source)

![QR Drop in black mode with Choose files and Compress video controls](assets/home-en.png)

## Get started

1. Download **QRDrop.exe** from this repository’s **Releases** section. Run it on Windows 10 or 11 with .NET Framework 4.8.
2. Connect your PC and phone to the same trusted home network. Ethernet on the PC works if both devices share a local IPv4 subnet.
3. Drop up to 200 files into the window or click **Choose files**. If Windows asks, allow QR Drop on the private home network only.
4. Scan the code with the phone camera and open the link. Tap **Download original** next to each file you want.
5. Keep QR Drop open until your phone finishes downloading. Click **Stop sharing** to revoke the link and close active connections.

The QR code contains a temporary local URL. Original files are streamed from disk without re-encoding. QR Drop does not upload them to a cloud service. Folders should be zipped first.

## Compress a video

Select **Compress video** on the home screen and pick one video. If you already have a QR code for one video, choosing **Compress video** there closes that link and opens the same controls.

![Compression settings with 720p selected](assets/quality-en.png)

| Preset | Landscape limit | H.264 CRF | AAC target | Suggested use |
| --- | --- | --- | --- | --- |
| High quality | 1920 × 1080 | 21 | 160 kb/s | Keep more detail in captions and edits |
| Balanced | 1280 × 720 | 25 | 128 kb/s | Everyday phone viewing |
| Smallest preset | 854 × 480 | 29 | 96 kb/s | Quick previews |

Portrait videos use the rotated limits. QR Drop keeps the aspect ratio for standard square-pixel video and does not upscale small clips.

- **Compress + QR** saves the new MP4 and shares that copy. The QR screen shows both file sizes.
- **Compress only** saves the MP4 locally without opening a network listener. This works offline.

Choose a new filename. QR Drop refuses to overwrite an existing file. Cancelling an encode discards its unfinished copy. Stopping a transfer leaves the saved MP4 on disk.

Compression is lossy. The output uses H.264 video and the first audio track, if present, encoded as stereo AAC. Extra audio tracks, chapters and subtitles are omitted. An already optimized clip may get larger. Use original sharing for exact quality, HDR, subtitles or multiple audio tracks.

### FFmpeg requirement

Original sharing needs no FFmpeg installation. Compression uses an external **ffmpeg.exe** with libx264 and AAC support. It is not bundled. Pick a Windows build from the [FFmpeg download page](https://ffmpeg.org/download.html), add its `bin` folder to your user PATH, then restart QR Drop. Check discovery in a new PowerShell window with `Get-Command ffmpeg.exe`.

## Privacy and network limits

Use a trusted private network. Transfers use unencrypted HTTP. Anyone on the same subnet who has the link can download the selected files while sharing is active. Keep the QR code out of public screenshots and streams.

QR Drop binds to one local IPv4 address and assigns a new random link to each session. The phone page uses no external scripts or fonts. The app remembers language and theme in `%LOCALAPPDATA%\QRDrop`.

## If the page times out

- Check the network selector at the top. Choose your home Wi-Fi or Ethernet adapter. Guest networks may isolate devices.
- Confirm that the phone is on the same local network and that a VPN is not blocking local traffic.
- Check the Windows firewall entry for **QRDrop.exe** on your trusted private network.
- Click **Copy link** and open the link on the PC. If that works but the phone times out, check local network access and firewall settings.
- Scan the current code after restarting a transfer. Old links expire. Compression changes transfer size and cannot fix a page that never opens.

On iPhone, open the downloaded MP4 in **Files**, tap **Share**, then choose **Save Video** if available.

## Build from source

On Windows with the .NET Framework 4.x C# compiler and WPF installed, run the following in the repository root.

```powershell
.\build.cmd
```

The build produces `QRDrop.exe` next to the script. It embeds the XAML, icon and phone page. No NuGet restore is needed. See [the test checklist](TESTING.md) for a manual release check.

## Project files

| File | Purpose |
| --- | --- |
| App.cs, Controls.cs, ui.xaml | Desktop window, settings and compression controls |
| Video.cs | Local FFmpeg job, progress and cancellation |
| Share.cs, phone.html | Local server, download page and byte-range requests |
| Qr.cs | QR encoding and rendering |
| build.cmd, drop.ico | Windows build command and application icon |


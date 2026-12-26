---
title: Install SlideFiller
sidebar_label: Install
---

There is no installer. You download one package, unpack it where you want to keep it, and open the app from there.

## Download

Get the file for your system from the [latest release](https://github.com/thnhmai06/SlideFiller/releases/latest).

| System | Processor | File |
|---|---|---|
| Windows | Intel or AMD | [`SlideFiller-win-x64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-x64-Portable.zip) |
| Windows | ARM | [`SlideFiller-win-arm64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-win-arm64-Portable.zip) |
| macOS | Apple silicon (M series) | [`SlideFiller-osx-arm64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-arm64-Portable.zip) |
| macOS | Intel | [`SlideFiller-osx-x64-Portable.zip`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-osx-x64-Portable.zip) |
| Linux | Intel or AMD | [`SlideFiller-linux-x64.AppImage`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-x64.AppImage) |
| Linux | ARM | [`SlideFiller-linux-arm64.AppImage`](https://github.com/thnhmai06/SlideFiller/releases/latest/download/SlideFiller-linux-arm64.AppImage) |

## Open it the first time

The packages are not signed, so your system asks before it opens one. Download SlideFiller only from the page above.

### Windows

1. Unpack the `.zip` file into a folder you can write to, such as one in your user folder. Updates replace files there.
2. Open **SlideFiller**.
3. If Windows says "Windows protected your PC", choose **More info**, then **Run anyway**.

### macOS

1. Unpack the `.zip` file and move **SlideFiller** to **Applications**.
2. If macOS says that the app is damaged or cannot be checked, run this once in the Terminal:

   ```bash
   xattr -dr com.apple.quarantine /Applications/SlideFiller.app
   ```

3. Open **SlideFiller**.

### Linux

1. Allow the file to run:

   ```bash
   chmod +x SlideFiller-*.AppImage
   ```

2. Open it.

## Change the language

The app starts in English. To switch to Vietnamese, open **Settings** at the top right, choose **Appearance** and set **Language**. It changes at once.

## Remove the app

Quit SlideFiller, then delete the app. Your settings, runs and logs are in a separate folder. Delete that one too if you do not want to keep them:

| System | Folder |
|---|---|
| Windows | `%LOCALAPPDATA%\SlideFiller` |
| macOS | `~/Library/Application Support/SlideFiller` |
| Linux | `~/.local/share/SlideFiller` |

The presentations you made are in the folders you chose for them. Removing the app does not touch them.

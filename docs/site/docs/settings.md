---
title: Settings
---

Open the settings with the gear at the top right or with <kbd>Ctrl</kbd>+<kbd>,</kbd>.

![The settings](/img/en/settings.png)

## Settings window

On the left are the groups. A dot beside one means that it has changes you have not saved. On the right are the settings of the group.

| Button | What it does |
|---|---|
| **Save** | Applies the changes, also to runs that are at work |
| **Discard changes** | Goes back to what was saved |
| **Restore defaults** | Puts network, performance and preview back to their defaults, after a question |

Settings under **Appearance** apply at once, without **Save**. If you close the window with changes left, you are asked whether to save them. A number that is not allowed is marked, with the reason under it.

## Appearance

| Setting | Default | Meaning |
|---|---|---|
| **Language** | English | English or Vietnamese |
| **Theme colors** | System | **Light**, **Dark**, or **System** to follow your computer. The button at the top right of the app changes this too |
| **Close to tray**, on macOS **Close to Dock** | On | Closing the window [keeps the app running](controls.md#closed-window-and-exit) |

If your system has no tray, the last setting is off and cannot be changed.

## Network

### Retries

| Setting | Default | Meaning |
|---|---|---|
| **Number of retries** | 3 | How often a picture that failed to download is tried again. 0 means never |
| **Download timeout** | 30 seconds | How long to wait for a server that sends nothing. At least 1 |
| **Retry delay** | 16 seconds | The longest wait before the next try. 0 means at once |

### Downloads

| Setting | Default | Meaning |
|---|---|---|
| **Largest picture** | 50 MB | Larger pictures are skipped. 0 means no limit |
| **Download speed limit** | 0 | For all picture downloads together, in KB per second. 0 means no limit |

### Proxy

Switch on **Use a proxy** if your network needs one. More fields appear:

| Field | What to enter |
|---|---|
| **Proxy address** | The address and port, such as `proxy.local:8080` |
| **User name**, **Password** | Only if the proxy asks for them. The eye shows the password |
| **Domain** | The Windows domain, if your company uses one |

The proxy is used for pictures and for updates.

## Performance

**Worksheets at once** is how many worksheets are made at the same time, 5 by default and at least 1. A higher number can be faster on a strong computer and needs more memory. If your computer becomes slow during a run, lower it.

If you lower it during a run, the worksheets that have to give way save their slides and wait for their turn.

## Preview

**Fallback font** replaces fonts your computer does not have, Arial by default. It only affects the previews in the app. The presentations keep the fonts of the template.

## Diagnostics

**Folders** shows where SlideFiller keeps its settings, runs, previews and logs. Click the path to copy it, or **Open folder** to go there.

**Log** is the log of the app itself, and is added to while you look. Click the number of warnings or errors to go through them, and **Copy the log** to take it with you. You need it when you [report a bug](faq.md#bug-reports).

## Keyboard shortcuts

| Keys | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>1</kbd>, <kbd>2</kbd>, <kbd>3</kbd> | Open New, Progress, Results |
| <kbd>Ctrl</kbd>+<kbd>,</kbd> | Open the settings |
| <kbd>Ctrl</kbd>+<kbd>Enter</kbd> | [Start the run](start.md#run-button) |
| <kbd>Alt</kbd>+<kbd>↑</kbd>, <kbd>↓</kbd> | Move a line in [Progress](controls.md#order-and-priority) or a [crop](pictures.md#crops) |
| <kbd>Ctrl</kbd>+<kbd>A</kbd> | [Choose all](controls.md#several-at-once), while choosing |
| <kbd>Shift</kbd>+click on a count | Go to the previous warning or problem |
| <kbd>Esc</kbd> | Close a dialog, stop choosing |

The boxes for columns have [shortcuts of their own](placeholders.md#columns-of-a-placeholder).

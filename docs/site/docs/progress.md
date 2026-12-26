---
title: Follow and control a run
sidebar_label: Progress
---

The **Progress** tab shows the runs that are not over. Open a run to see its workbooks, open a workbook to see its worksheets, and open a worksheet to see its rows and its log.

![A run at work](/img/en/progress.png)

## The order is the priority

The list is a queue: what is higher goes first. Drag a run, a workbook or a worksheet to another place, or send a run to the top or the bottom. This works while they run. A worksheet that has to give way saves its slides and goes on when it is its turn again.

By default five worksheets are made at the same time. You can change that in the [settings](settings.md#performance).

## Pause, resume, stop

| Action | What happens |
|---|---|
| **Pause** | Finished slides are saved, and the files are closed. Resume whenever you like |
| **Resume** | Goes on after the last saved slide. Also for worksheets that failed |
| **Stop** | Finished slides are saved, and the worksheet is over. It cannot be resumed |

The buttons are there for a run, a workbook and a worksheet. To act on several at once, click **Choose**.

## Change files during a pause

While a run is paused you can open its files and edit them. When you resume:

- New content of the workbook is used from the next slide on. Slides that are already made do not change.
- Changes you made to the unfinished presentation stay.
- If you deleted the presentation, it is made again from the first slide.

:::caution Do not insert or delete rows above the current one

SlideFiller goes on by position: after 9 slides it takes row 10. If you insert a row near the top, one row appears twice. If you delete one, another is left out. Add new rows at the end.

:::

## Close the window or quit

Closing the window does not end the app. It stays in the system tray, or in the Dock on macOS, and the runs go on. While you work in another window, a notification tells you when a run is finished and when something in it fails for the first time.

To end the app, choose **Quit** in the tray menu, or press Cmd+Q on macOS. Finished slides are saved and the runs are paused. Resume them the next time.

If your system has no tray, or **Close to tray** is off in the settings, closing the window quits the app.

## After a crash or a power cut

Open SlideFiller again. The run is there, paused, and goes on when you resume it. Slides since the last save, up to about five minutes of work, are made again.

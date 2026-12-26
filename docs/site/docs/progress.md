---
title: Progress
---

The **Progress** tab shows the runs that are not over yet, and everything inside them. The number on the tab says how many there are.

![A run at work](/img/en/progress.png)

## Levels

There are four levels. Click a line to open it and see the next one. In each list one line is open at a time.

| Level | Icon | Inside it |
|---|---|---|
| Run | Two linked dots | Its log and its workbooks |
| Workbook | Sheet of paper | Its log and its worksheets |
| Worksheet | Grid | Its log and its rows. A worksheet makes one presentation |
| Row | Slide | The log of this row. A row makes one slide |

## Upper bar

The bar stays in sight while you scroll.

| Part | What it does |
|---|---|
| Totals on the left | How many runs there are, and how many of them are running |
| **Pause all**, **Resume all**, **Stop all** | Act on every run in the list. **Resume all** takes the place of **Pause all** once nothing is left to pause. See [Run controls](controls.md) |
| Search | [Finds](#search-and-filter) runs, workbooks and worksheets |
| **Choose** | [Picks several lines](controls.md#several-at-once) for one action |
| Funnel | [Filters](#search-and-filter) by status |

## Search and filter

**Search** looks in the names of runs, workbooks, worksheets and presentations. Accents do not matter, and small gaps are forgiven: `nhansu` finds *Nhân sự*. If the name of a run matches, you see all of it. Otherwise you see only the worksheets that match. Runs whose name matches come first.

The **funnel** keeps only worksheets with the statuses you tick: **Running**, **Waiting**, **Paused** or **Failed**. The box at the top of its list ticks all or none.

The bar shows how many runs were found. A run of which only a part matches says how many worksheets that is, and how many are hidden. **Show all** in it brings those into sight. If nothing matches, **Clear the search and filter** starts over.

While you search or filter, the order cannot be changed.

## Line of a run, workbook or worksheet

From left to right:

| Part | Meaning |
|---|---|
| Handle ⠿ | Drag it to [change the order](controls.md#order-and-priority) |
| Name | A dot behind the name of a run means that it is new and you have not opened it yet |
| Time, only for runs | When it started. Point at the name for the time it was created and the save folder |
| Folder and file buttons | See [Files](#files) |
| Number of warnings | Click it to open the next line in the log with a warning. <kbd>Shift</kbd>+click goes backwards |
| Status | See [Status](#status) |
| Slides | Those made and those to make, such as 04/07. A `?` means the rows are not counted yet |
| Bar | How far it is, in the colour of the status |
| Buttons on the right | [Pause or resume, and stop](controls.md#pause-resume-and-stop) |

## Status

| Status | Meaning |
|---|---|
| **Waiting** | Its turn has not come. It starts by itself |
| **Running** | Slides are being made |
| **Paused** | It waits for you to click **Resume** |
| **Done** | All slides are made |
| **Failed** | It ended with an error. Click the status to go to the place |
| **Stopped** | You ended it |

While a button takes effect, you see **Pausing…** or **Stopping…**.

A run or workbook has the status of what is inside it. If anything in it is running, it is running; then waiting, paused, failed and stopped count, in this order. It is done only when everything in it is. A red mark beside the status says that something inside has failed while the rest goes on.

## Files

| Button | Where | What it opens |
|---|---|---|
| **Open the folder** | Runs, workbooks and worksheets that are over | The folder with their presentations |
| **Open the presentation** | Worksheets that are over or paused and have at least one slide | The file in PowerPoint |

If the folder is gone, the nearest one that is left opens, and a notice says so.

## Rows of a worksheet

Open a worksheet to see its rows. The newest is kept in sight while the worksheet is running, and ten fit before the list scrolls.

![The rows of a worksheet, one of them open](/img/en/rows.png)

| Part | Meaning |
|---|---|
| Number on the left | The number of the slide in the presentation |
| **Row** … | The number of the row in the worksheet, not counting the row of column names. It differs from the number of the slide when you took only a range of rows |
| Warnings | How many this row has |
| State | See below |

Click a row to see its log: which column each text and picture came from.

The state of the row at work says what is happening: **Getting pictures**, **Waiting for the network**, **Cropping pictures**, **Saving**, or just **Working**. A finished row is **Done**, or **Error** if the worksheet failed on it.

**Go to row** appears when there are more than ten rows. Type a number and the list follows; <kbd>Enter</kbd> goes there at once. It tells you when a row is not made yet or does not exist.

## Failed worksheet

An open worksheet that failed shows the reason and what to do about it in red. The other worksheets go on. Correct the cause, then click **Resume** to go on after the last saved slide. If the whole run is over, you find it in [Results](results.md#failed-worksheets).

## End of a run

When everything in a run is done, stopped or failed, it moves to **Results**. If you have it open at that moment, it stays in Progress until you close it, so that nothing disappears while you are reading.

When there are no runs, **New run** takes you to New.

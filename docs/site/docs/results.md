---
title: Results
---

A run moves to the **Results** tab when it is finished, stopped or has failed. A dot on the tab means that there is a result you have not opened yet.

![A finished run](/img/en/results.png)

Most of the page works as in Progress:

- [Levels](progress.md#levels) of runs, workbooks, worksheets and rows
- [Search and filter](progress.md#search-and-filter), here with the statuses **Done**, **Stopped** and **Failed**
- [Line of a run](progress.md#line-of-a-run-workbook-or-worksheet), with the time it ended in place of the time it started
- [Files](progress.md#files) and [rows](progress.md#rows-of-a-worksheet)
- [Choosing several at once](controls.md#several-at-once)

There is no pause, no stop and no order to change. The rest of this page is what only Results has.

## Groups by age

Runs are grouped by the time they ended: **Today**, **Yesterday**, **Earlier this week**, **Last week** and so on up to **Older**. Weeks start on Monday. During a search the groups disappear, and the best match comes first.

## Warnings

A run can finish and still have warnings, for example a photo that could not be downloaded. Click the number of warnings to go to the rows it is about. [Errors and warnings](errors.md) explains them.

## Failed worksheets

If a worksheet failed, the others are not affected.

1. Click the status **Failed**. The worksheet opens and shows the reason and what to do about it.
2. Correct the cause.
3. Click **Resume** on the worksheet, its workbook or the run. **Resume all** in the upper bar takes every failed worksheet in the list.

The run goes back to **Progress**, and the app goes there with it. The slides that were already made are kept. Worksheets that are done or stopped are not touched.

## Corrections to a few rows

Results cannot be run again. To repair single slides, edit the presentation in PowerPoint, or start a new run that takes only those rows with [**Range**](workbooks.md#row-selection) in step 1. Choose another save folder for it, or it replaces the first file.

## Deletion

The bin on a line deletes a run, a workbook or a worksheet from Results. **Delete all** empties the list, and **Delete (n)** deletes what you chose.

You are asked first, and the question tells you what will happen:

- The history and the log are deleted.
- The presentations stay in their folder, also those that lack slides.
- Failed worksheets can no longer be resumed.
- A run with no worksheet left is deleted too, and its name is free again.
- Worksheets hidden by a search or filter are included when you delete a whole run or everything. The question says how many.

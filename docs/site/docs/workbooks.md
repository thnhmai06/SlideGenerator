---
title: Workbooks
---

Step 1, **Data**, decides which rows become slides.

![Step 1 with two worksheets and a preview of the rows](/img/en/step-1.png)

## Files you can use

SlideFiller reads `.xlsx`, `.xls`, `.xlsb`, `.xltx`, `.csv` and `.tsv`. It never changes your workbook. Files with macros (`.xlsm`) are not accepted; save them as `.xlsx` first.

A run can use several workbooks, but each one only once.

## How a worksheet should look

The first row that has content holds the names of the columns. Every row below it becomes one slide.

| Name | Role | City |
|---|---|---|
| Laura Bennett | Product Designer | Lisbon |
| Daniel Hughes | Illustrator | Dublin |

A title above the column names breaks this, because the title is then taken for the names. If two columns have the same name, only the first is used.

Cells are read the way Excel shows them, with their date and number formats. If a price should appear as `1,250.00 €` on the slide, format it like that in Excel. In a text, a cell with an error such as `#N/A` counts as empty.

:::note

SlideFiller does not calculate formulas. It takes the result that was saved with the file. Some programs save formulas without a result, and those cells are read as empty. Open and save such a file in Excel once.

:::

## Choose the rows

Clear the checkbox of a worksheet to leave it out. For the others, **Rows to take** has three choices:

| Choice | What it takes |
|---|---|
| **All** | Every row |
| **Range** | From one row to another, for example 11 to 20 |
| **Parts** | One of several equal parts, for example part 2 of 4 |

Rows are counted without the row of column names, so row 1 is the first row of data. **Preview** shows the first rows your choice takes.

*Parts* is useful for sharing a long list between computers: each one takes another part of the same workbook.

## Workbooks with a password

SlideFiller asks for the password when you add the file. If you close the app before you start the run, you have to type it again.

Once a run has started, its password is stored with it, in readable form, in the data folder of the app. It is needed to resume the run after a restart. Delete the run from **Results** when you no longer need it.

## CSV files

The character between the columns is found automatically among comma, semicolon, tab and `|`. If the preview shows everything in one column, choose the **Separator** yourself.

## Copy a setup to another workbook

When several workbooks use the same template, set up one, then click **Copy to…** on it and choose the others. The template and the rules for text and pictures are copied, less the columns the other workbook does not have. A picture whose columns are all missing has to be set up again. The choice of rows is not copied.

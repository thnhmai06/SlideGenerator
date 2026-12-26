---
title: Data
---

Step 1, **Data**, decides which worksheets and rows become slides. How the workbook itself should look is described in [Workbook preparation](prepare-workbook.md).

![Step 1 with two worksheets and a preview of the rows](/img/en/step-1.png)

The line of the closed step shows how many worksheets are chosen and how many rows they give.

## Separator

Only for `.csv` and `.tsv` files. It is the character between the columns: comma, semicolon, tab or pipe (`|`). **Detect automatically** is right nearly always. If the preview shows everything in one column, choose the character yourself.

## Worksheet choice

- The **checkbox** of a worksheet takes it into the run. Each chosen worksheet makes one presentation.
- **Select all** takes or leaves out all of them. During a search it reads **Select all found** and applies to those in sight.
- **Search worksheets** narrows the list down. What you chose outside the search stays chosen.

The line of each worksheet shows its number of rows, the rows to take, and what comes out: the number of slides, **Skipped**, or **Invalid filter**.

## Rows to take {#row-selection}

| Choice | Fields | What it takes |
|---|---|---|
| **All** | | Every row |
| **Range** | **From**, **To** | From one row to another, for example 11 to 20 |
| **Parts** | **Part**, **Number of parts** | One of several equal parts, for example part 2 of 4 |

Rows are counted without the row of column names, so row 1 is the first row of data. **To** may be larger than the number of rows; the run then ends with the last one.

*Parts* is useful for sharing a long list between computers: each one takes another part of the same workbook.

## Preview

**Preview** opens a table under the worksheet. Above it you read which rows are used, for example *Uses rows 11 to 20 (total: 54)*. The table shows the first 20 of them, with their row numbers. Columns you use in step 3 or 4 are marked.

## Notices about a worksheet

| Notice | What to do |
|---|---|
| The data of this worksheet is not used in step 3 or step 4 | None of its columns is assigned anywhere. Assign one, or leave the worksheet out |
| Only one column was read | Choose another **Separator** |
| The first row does not look like a row of column names | Most columns have no name. Remove titles above the names |
| Several columns are named … | Only the first is used. Rename the others if you need them |
| No content in this range | The range starts after the last row, so no file is made |
| This worksheet has no content | No file is made for it |

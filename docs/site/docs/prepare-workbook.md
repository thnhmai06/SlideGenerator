---
title: Workbook preparation
---

A workbook holds the data. Each worksheet in it becomes one presentation, and each row becomes one slide.

## Supported files

| File | Notes |
|---|---|
| `.xlsx`, `.xls`, `.xlsb`, `.xltx` | Excel workbooks and Excel templates |
| `.csv`, `.tsv` | Text files. They count as a workbook with one worksheet |

Save files with macros (`.xlsm`) as `.xlsx` first. SlideFiller never changes your workbook.

## Worksheet layout

The first row that has content holds the names of the columns. Every row below it becomes one slide.

| Name | Role | City | Photo |
|---|---|---|---|
| Laura Bennett | Product Designer | Lisbon | `https://example.com/laura.jpg` |
| Daniel Hughes | Illustrator | Dublin | `https://example.com/daniel.jpg` |

- **No title above the names.** A title such as "Staff list 2026" would be taken for the column names.
- **A different name for each column.** If two columns have the same name, only the first is used. Upper and lower case count as the same.
- **A name for each column you need.** A column without a name cannot be used.
- **One worksheet per presentation.** Put rows that belong in different files into different worksheets. The name of the worksheet becomes the name of the file.

## Text cells

Cells are read the way Excel shows them, with their date and number formats. If a price should appear as `1,250.00 €` on the slide, format it like that in Excel.

| Cell | On the slide |
|---|---|
| Text, number or date | What Excel shows in the cell |
| Empty | Nothing, unless you assign a second column to fall back on |
| An error such as `#N/A` | Counts as empty |
| `Figma, Sketch, Blender` | The text as it is, or a [list](prepare-template.md#lists) if the template asks for one |
| `{"City": "Lisbon"}` | The text as it is, or [one of its fields](prepare-template.md#json-fields) |

:::note

SlideFiller does not calculate formulas. It takes the result that was saved with the file. Some programs save formulas without a result, and those cells are read as empty. Open and save such a file in Excel once.

:::

## Picture cells

Write where the picture is. A picture inserted into the cell in Excel is not read.

| Cell | Example | Needs |
|---|---|---|
| Link to a picture | `https://example.com/laura.jpg` | The link has to open the picture itself, not a page that shows it. `https://` can be missing |
| Google Drive link to a file | `https://drive.google.com/file/d/…` | Shared so that anyone with the link can view it |
| Google Drive link to a folder | `https://drive.google.com/drive/folders/…` | Shared in the same way. The first file in the folder is used |
| Path on your computer | `D:\Photos\laura.jpg` | The complete path, and [**Allow picture paths on this computer**](run.md#picture-paths-on-this-computer) switched on |

A path such as `photos\laura.jpg` is not complete and does not work.

## Passwords

A workbook may have a password. SlideFiller [asks for it](run.md#workbook-with-a-password) when you add the file.

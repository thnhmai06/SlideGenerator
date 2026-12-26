---
title: Read the log of a run
sidebar_label: The log
---

Every run, workbook and worksheet has a **Log**. It says what happened to each row, and is the place to look when a slide is not as you expected.

Open a worksheet in **Progress** or **Results**. Choose a row to see only its lines, or go through the warnings and errors with the counts in the heading of the log.

## Lines about a row

| Line | Meaning |
|---|---|
| Filled 4 placeholders: Name ← Name, … | Which column each text came from |
| … (Nickname is blank) | A column was skipped, and why |
| Placed a picture in "Photo" from column "Photo" | Where the picture came from |
| … found no face and used the next crop | The first crops did not work and another did |
| No text for 1 placeholder, left empty | All columns were empty in this row |
| No picture for "Photo", … | No column gave a usable picture, and what was used instead |
| Made slide 5 | The slide is finished |

The number of a row does not count the row of column names, so row 1 is row 2 in Excel when the names are in the first row.

## Share a log

Click **Copy the log**. It has no content of your cells except what is in the picture columns, usually links and paths. It does have file paths and the names of worksheets and columns, so read it before you post it somewhere.

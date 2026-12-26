---
title: Log
---

The log says what happened and when. It is the place to look when a slide is not as you expected. Runs, workbooks, worksheets and rows each have one, in **Progress** and in **Results**.

## Levels of the log

| Log of | What it holds |
|---|---|
| A run | Start, pauses, end |
| A workbook | Whether the file could be opened |
| A worksheet | How many rows were read, when the presentation was saved, and why it failed |
| A row | Which column each text and picture came from |

## Log box

| Part | What it does |
|---|---|
| **Click to expand** | The box shows the last three lines at first. Click it to read all of them |
| **Collapse** | Makes the box small again |
| Number of warnings, number of errors | Go to the next line of that kind. <kbd>Shift</kbd>+click goes backwards |
| **Copy the log** | Copies all lines. The button is there while the box is expanded |
| **Resumed at** … | A line across the log. What is above it happened before the run was resumed |

While something is running, new lines are added by themselves.

## Lines about a row

| Line | Meaning |
|---|---|
| Filled 4 placeholders: Name ← Name, … | Which column each text came from |
| … (Nickname is blank) | A column was skipped, and why |
| Placed a picture in "Photo" from column "Photo" | Where the picture came from |
| … found no face and used the next crop method | The first crop methods did not work and another did |
| No text for 1 placeholder, left empty | All columns were empty in this row |
| No picture for "Photo", … | No column gave a usable picture, and what was used instead |
| Created slide 5 | The slide is finished |

The number of a row does not count the row of column names, so row 1 is row 2 in Excel when the names are in the first row.

## Log sharing

Click **Copy the log**. It has no content of your cells except what is in the picture columns, usually links and paths. It does have file paths and the names of worksheets and columns, so read it before you post it somewhere.

The app has a log of its own under **Settings > [Diagnostics](settings.md#diagnostics)**.

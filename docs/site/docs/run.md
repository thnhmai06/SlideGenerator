---
title: Run information
---

The upper part of **New** holds what counts for the whole run: its name, where the files go, their format, and the workbooks it uses.

![The run information](/img/en/run-info.png)

## Run name

The name tells the run apart in **Progress** and **Results**, and is also the name of its log. It can have up to 100 characters.

Until you type one, the run takes the file name of the first workbook, with (2), (3) and so on behind it if that name is taken. Empty the field to go back to this.

The name has to be unique. To use one again, delete the old run from [Results](results.md#deletion) first.

## Save folder

Type a full path, such as `D:\Slides`, or click **Choose…**. The folder is made if it does not exist. SlideFiller makes a folder in it for each workbook, and in that a file for each worksheet:

```text
Save folder/
└── Staff/            the workbook
    ├── Design.pptx   the worksheet
    └── Support.pptx
```

A line under the field tells you when the path cannot be used:

| Message | Cause |
|---|---|
| Enter a full path | The path starts in the middle, such as `Slides\May` |
| A path cannot contain `< > " \| ? *` | One of these characters is in the path, or a colon that does not follow the drive letter |
| A folder or file name cannot end with a space or a dot | Windows drops these, so the folder would get another name |
| Windows does not allow the name | Names such as `CON` and `NUL` are reserved |
| … longer than 255 characters | A single folder or file name is too long |
| Cannot write to this folder | You have no right to write there, or the drive is not connected |

The field is empty again after each run, so that you do not write over the last results by accident.

## File format

- `.pptx` is a normal presentation.
- `.ppsx` opens as a slide show. To edit it, open it from within PowerPoint.

The choice applies to all files of the run.

## Picture paths on this computer

**Allow pictures from this computer** lets cells name pictures by their path, such as `D:\Photos\laura.jpg`. While it is off, only links are used.

It is off at first, so that a workbook from someone else cannot put files of yours on a slide unnoticed.

## List of workbooks

Under the run information are the workbooks of the run, with their number.

**Adding.** Drag files into the window, or click **Add workbook**. You can add several at once. Files of another kind, and workbooks already in the list, are skipped, and a notice says which. A new workbook starts with the template and the replacements of the one above it.

**Search workbooks** narrows the list down while you type. Accents and small gaps do not matter.

**Files saved in the meantime.** When you change a workbook or a template in another program and come back, the app reads it again by itself and tells you so for a few seconds. Your settings stay.

### Heading of a workbook

Click the heading to open or close a workbook. One is open at a time.

| Part | What it does |
|---|---|
| File name | When two files have the same name, the folder is shown too |
| Summary | The number of presentations and slides, or what the file is waiting for: **Reading the file…**, **Password required**, **File not found**, **Cannot read the file** |
| Warnings and problems | How many there are in this workbook |
| **Copy to…** | [Copies the setup](#same-setup-for-other-workbooks) to other workbooks. It needs at least two workbooks |
| **Remove workbook** | Takes it out of the run. The file stays on your computer. You are asked first if you have already set something up |

### File of a workbook

An open workbook starts with **Workbook file path**. You can type another path; <kbd>Enter</kbd> applies it and <kbd>Esc</kbd> brings the old one back.

- **Open file** opens the workbook in Excel, or whatever program opens such files.
- **Open folder** shows where it is.
- **Change** picks another file. The template, filters and replacements of the workbook are lost, so you are asked first.
- **Try again** appears when the file could not be read, for example because another program has it locked.

Below that are the five steps, one open at a time. While a step is closed, its line sums up what you chose. The next pages describe them one by one.

### Workbook with a password

A field for the password appears instead of the steps. The eye shows what you type. **Unlock** reads the file.

If you close the app before you start the run, you have to type the password again.

Once a run has started, its password is stored with it, in readable form, in the data folder of the app. It is needed to resume the run after a restart. Delete the run from **Results** when you no longer need it.

### Same setup for other workbooks

Set up one workbook, then click **Copy to…** on it. The window lists the others, and says for each what would happen:

| State | Meaning |
|---|---|
| same template | All its old replacements are replaced by the new ones |
| replaces … | It gets this template instead of its own, and then the replacements |
| no template yet | It gets the template and the replacements |
| reading the file, cannot read the file, password required | It cannot be chosen now |

Search by name, tick the workbooks you want, or tick **Select all**, then click **Copy settings**. You are asked once more if old settings would be overwritten.

Columns the other workbook does not have are left out. A picture whose columns are all missing has to be set up again. The choice of worksheets and rows is not copied.

## Clear all

**Clear all**, at the top right, empties the whole page. Tick **Only remove the workbooks** to keep the name, folder and format. This cannot be undone. Files on your computer are not touched.

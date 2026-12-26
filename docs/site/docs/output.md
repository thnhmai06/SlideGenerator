---
title: Check and start the run
sidebar_label: Name, folder and checks
---

## Name, folder and format

At the top of **New** you set what counts for the whole run.

**Run name** tells runs apart in Progress and Results. It has to be unique. To use a name again, delete the old run first.

**Save folder** is where the presentations go. SlideFiller makes a folder for each workbook and a file for each worksheet in it:

```text
Save folder/
└── Staff/            the workbook
    ├── Design.pptx   the worksheet
    └── Support.pptx
```

**File format** is `.pptx` for a normal presentation, or `.ppsx` for one that opens as a slide show.

The save folder is empty again after each run, so that you do not write over the last results by accident.

## Look at step 5

Step 5, **Presentations to make**, lists every file of the run with its number of slides.

![Step 5 with the two presentations](/img/en/step-5.png)

SlideFiller checks your files while you set up the run and tells you about two kinds of findings:

- A **problem** has to be fixed before the run can start.
- A **warning** does not stop you, but the result may not be what you want.

They are counted at the bottom of the window. Click a count to go to the place. [Errors and warnings](errors.md) explains each one.

If a file with the same name is already there, you are asked before it is replaced. The old file is lost as soon as the first slides of the new one are saved.

## Start

Click **Run** or press <kbd>Ctrl</kbd>+<kbd>Enter</kbd>. The files are checked once more. If something changed that breaks the run, nothing is made and you see what it is.

![Everything is ready to run](/img/en/new-ready.png)

What you set up in **New** is kept when you close the app, except for passwords. It is cleared when the run starts.

---
title: Questions and answers
sidebar_label: FAQ
---

## Do I need PowerPoint or Excel?

No. You need a program that can edit `.pptx` files to design the template, and that can be another one than PowerPoint.

## Are my files uploaded?

No. Everything happens on your computer. SlideFiller connects to the addresses of the pictures in your workbook and to GitHub for updates.

## How many slides can I make?

Runs of tens of thousands of slides work. PowerPoint itself becomes slow with very large files, so consider splitting the data over several worksheets.

## Can one row make several slides?

No, a row makes one slide. For two different slides per row, add a second run with the other template slide.

## Can several worksheets go into one presentation?

No, each worksheet becomes a file of its own. Put the rows into one worksheet, or merge the files in PowerPoint.

## Why does `{{Name}}` still appear on my slides?

No column is assigned to it in step 3, or the braces in that text box do not match. See [Placeholders](placeholders.md#when-a-text-is-not-replaced).

## Why does a preview look different from PowerPoint?

The preview is drawn without PowerPoint. Fonts your computer lacks are replaced, and SmartArt in finished files is not drawn. Open the presentation to see how it really looks.

## Why was the wrong part of a photo cut off?

Change the [crops](pictures.md#crops) of that picture. The log of the row says when no face was found.

## Where does the app keep its data?

In a folder of your user account. **Settings > Diagnostics** shows and opens it. See also [Remove the app](install.md#remove-the-app).

## Report a bug

Open **About** and click **Report a bug**. Write what you did, what you expected and what happened. The log of the run helps, and so does a small template and workbook that show the problem. Reports are public, so remove personal data first.

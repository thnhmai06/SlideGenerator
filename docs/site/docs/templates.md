---
title: Prepare a template
sidebar_label: Templates
---

A template is an ordinary PowerPoint file, `.pptx` or `.potx`. SlideFiller copies one slide of it for each row. Files with macros and files with a password are not accepted.

## Make the slide

1. Design the slide in PowerPoint as it should look, with sample content.
2. Replace each text that changes with a placeholder: the name of the data in double braces, such as `{{Name}}`. Format it like normal text; the data takes over the font, size and colour.
3. Insert a picture wherever a picture from the workbook should go. Any picture will do, because only its place, size and shape matter. To get a round photo, use **Picture Format > Crop > Crop to Shape** in PowerPoint.
4. Save the file.

It helps to give placeholders the same names as your columns, but they do not have to match. You connect the two in the app.

:::tip Name your pictures

SlideFiller lists pictures by their name in PowerPoint, which is something like *Picture 7* at first. Rename them in **Home > Arrange > Selection Pane** to know which is which. Pictures with the same name on a slide all get the same picture.

:::

## Where placeholders work

You can put them in text boxes, shapes, table cells, SmartArt graphics, and the titles, labels and text boxes of charts.

They also work in the speaker notes when you switch on **Replace in notes too** in step 3. Otherwise the notes are copied as they are.

The names of the series and categories of a chart come from its data and are not filled.

## Choose the slide

In step 2 of the app, choose the template and then the slide to copy. Only this slide is used; the others in the file are ignored.

![Step 2 with the template slide](/img/en/step-2.png)

If you change the template while the app is open, it reads the file again by itself.

## What the made slides keep

Each slide is a full copy: the layout, animations, charts, SmartArt and notes stay, and you can go on editing in PowerPoint. Two things are left out:

- comments
- links to other slides of the template, which would lead nowhere. You get a [warning](errors.md#slide-links-removed) about them.

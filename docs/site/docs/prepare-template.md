---
title: Template preparation
---

The template is an ordinary PowerPoint file. SlideFiller copies one slide of it for each row and fills in the data.

## Supported files

`.pptx` and `.potx`. Files with macros and files with a password are not accepted.

## Template slide

1. Design the slide in PowerPoint as it should look, with sample content.
2. Replace each text that changes with a placeholder: a name in triple braces, such as `{{{Name}}}`.
3. Insert a picture wherever a picture from the workbook should go.
4. Name those pictures.
5. Save the file.

![A template slide with four placeholders and a round picture](/img/en/template.png)

The file can have several slides. You choose the one to copy in the app, and the others are ignored.

## Text placeholders

Format a placeholder like normal text. The data takes over its font, size and colour.

It helps to give placeholders the same names as your columns, but they do not have to match. You connect the two in [step 3](placeholders.md).

You can put placeholders in:

- text boxes and shapes
- table cells
- SmartArt graphics
- the titles, labels and text boxes of charts
- the speaker notes, when **Replace in notes too** is on in step 3

The names of the series and categories of a chart come from its data and are not filled.

## Pictures

Any picture will do, because only its place, size and outline matter. To get a round photo, use **Picture Format > Crop > Crop to Shape** in PowerPoint. A shape filled with a picture works too.

SlideFiller lists pictures by their name in PowerPoint, which is something like *Picture 7* at first. Rename them in **Home > Arrange > Selection Pane** to know which is which. Pictures with the same name on a slide all get the same picture.

## Placeholder syntax

Placeholders follow the [Mustache](https://mustache.github.io/mustache.5.html) syntax. `{{{Name}}}` is all most templates need. The rest is for text that depends on the data.

| Write | To get |
|---|---|
| `{{{Name}}}` | The value |
| `{{#Tags}}…{{/Tags}}` | The text in between, once for each item |
| `{{^Tags}}…{{/Tags}}` | The text in between, only when there is no value |
| `{{{.}}}` | The current item, inside a block |
| `{{{Person.City}}}` | A field of a JSON value |
| `{{!note}}` | Nothing. It is a note to yourself |

A value has three braces on each side, the start and end of a block only two. With three, the text of a block is neither repeated nor left out.

Partials and changing the braces, two other features of Mustache, do not work here.

### Conditional text

With this text, people without a number get "No phone":

```text
{{#Phone}}Call {{{.}}}{{/Phone}}{{^Phone}}No phone{{/Phone}}
```

The row still gets a warning, because the cell is empty. Write `{{{.}}}` inside the block and not the name again: a cell with a comma is a list there.

Assign the column to `Phone` once. It counts for every place the name is used.

### Lists

Write the items in one cell, separated by commas: `Figma, Sketch, Blender`. A cell with a colon in it is not split. Then this text:

```text
{{#Tools}}• {{{.}}} {{/Tools}}
```

becomes `• Figma • Sketch • Blender`.

### JSON fields

If a cell holds `{"City": "Lisbon", "Country": "Portugal"}` and its column fills `Address`, then `{{{Address.City}}}` gives `Lisbon`.

:::caution

Because a dot reads a field, a placeholder cannot have a dot in its name. For a column named `S.T.T`, write a placeholder such as `{{{STT}}}` and assign the column to it.

:::

### Unreplaced text

A block that is opened and not closed, such as `{{#Tags}}` without `{{/Tags}}`, leaves the text box as it is. Check the braces first when a placeholder shows up on the finished slides.

## Content of the made slides

Each slide is a full copy: the layout, animations, charts, SmartArt and notes stay, and you can go on editing in PowerPoint. Two things are left out:

- comments
- links to other slides of the template, which would lead nowhere. You get a [warning](errors.md#slide-links-removed) about them. Links to websites stay.

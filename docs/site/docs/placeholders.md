---
title: Placeholders and text
sidebar_label: Placeholders
---

In step 3, **Replace text**, you say which column fills each placeholder of the slide.

![Step 3 with a column for each placeholder](/img/en/step-3.png)

## Give a placeholder its columns

Click a column below the box to add it, or type its name. Usually one is enough.

With several columns, the first one that has something in it is used. If *Nickname* comes before *Name*, people with a nickname get that and everyone else gets their name. Drag the columns to change the order.

Three things can happen to a placeholder:

| Situation | On the slide |
|---|---|
| A column has content | The content |
| All its columns are empty in this row | Nothing, and the row gets a [warning](errors.md#texts-missing) |
| No column is assigned | The placeholder as you wrote it, so that you notice. A block of this name can disappear instead |

## More than a value

Placeholders follow the [Mustache](https://mustache.github.io/mustache.5.html) syntax. `{{Name}}` is all most templates need. The rest is for text that depends on the data.

| Write | To get |
|---|---|
| `{{Name}}` | The value |
| `{{#Tags}}…{{/Tags}}` | The text in between, once for each item |
| `{{^Tags}}…{{/Tags}}` | The text in between, only when there is no value |
| `{{.}}` | The current item, inside a block |
| `{{Person.City}}` | A field of a JSON value |
| `{{!note}}` | Nothing. It is a note to yourself |

Partials and changing the braces, two other features of Mustache, do not work here.

### Show text only when there is a value

With this text, people without a number get "No phone":

```text
{{#Phone}}Call {{.}}{{/Phone}}{{^Phone}}No phone{{/Phone}}
```

The row still gets a warning, because the cell is empty. Write `{{.}}` inside the block and not the name again: a cell with a comma is a list there.

Assign the column to `Phone` once. It counts for every place the name is used.

### Repeat text for a list

Write the items in one cell, separated by commas: `Figma, Sketch, Blender`. A cell with a colon in it is not split. Then this text:

```text
{{#Tools}}• {{.}} {{/Tools}}
```

becomes `• Figma • Sketch • Blender`.

### Use fields of a JSON value

If a cell holds `{"City": "Lisbon", "Country": "Portugal"}` and its column fills `Address`, then `{{Address.City}}` gives `Lisbon`.

:::caution

Because a dot reads a field, a placeholder cannot have a dot in its name. For a column named `S.T.T`, write a placeholder such as `{{STT}}` and assign the column to it.

:::

## When a text is not replaced

A block that is opened and not closed, such as `{{#Tags}}` without `{{/Tags}}`, leaves the text box as it is. Check the braces first when a placeholder shows up on the finished slides.

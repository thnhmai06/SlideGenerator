---
title: Replace text
---

In step 3, **Replace text**, you say which column fills each placeholder of the slide.

![Step 3 with a column for each placeholder](/img/en/step-3.png)

The step needs a template. The line of the closed step shows how many placeholders have a column.

## Notes

**Replace in notes too** appears when the notes of the slide have placeholders. When it is on, they are filled as well. When it is off, the notes are copied as they are. Placeholders that are only in the notes are listed under **In the notes**.

## List of placeholders

Each line has the name of a placeholder on the left and the box for its columns on the right. A placeholder used in several places has one line. **Find a placeholder** narrows the list down, and a long list scrolls.

## Columns of a placeholder

Add a column in one of two ways:

- Click its name below the box, such as **+ Name**.
- Type in the box. Matching columns are suggested; <kbd>Enter</kbd> adds the name.

Usually one column is enough. With several, the first one that has something in it is used, and the numbers in the box show the order. If *Nickname* comes before *Name*, people with a nickname get that and everyone else gets their name.

| Action in the box | Mouse | Keys |
|---|---|---|
| Change the order | Drag the column | <kbd>Alt</kbd>+<kbd>←</kbd>, <kbd>→</kbd> |
| Remove a column | Point at it and click × | <kbd>Delete</kbd> |
| Rename a column | Click it | <kbd>Enter</kbd> |
| Select several | Drag from a gap | <kbd>Shift</kbd>+<kbd>←</kbd>, <kbd>→</kbd> |
| Select all | | <kbd>Ctrl</kbd>+<kbd>A</kbd> |

**Typing tips** above the list shows all of them.

## Text on the slide

| Situation | On the slide |
|---|---|
| A column has content | The content |
| All its columns are empty in this row | Nothing, and the row gets a [warning](errors.md#texts-missing) |
| No column is assigned | The placeholder as you wrote it, so that you notice. A block of this name can disappear instead |

Conditions, lists and fields of a JSON value are written in the template. See [Placeholder syntax](prepare-template.md#placeholder-syntax).

## Notices about a placeholder

| Notice | What to do |
|---|---|
| No column is assigned to this placeholder | Add one, or leave it if the braces should stay on the slide |
| No chosen worksheet has the assigned columns | Check the names, or choose the right worksheet in step 1. The text would be empty |
| The template slide no longer has this placeholder | It was renamed or removed in PowerPoint. Pick the new one in **Move to another placeholder…**, or click **Remove rule** |

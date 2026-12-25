# Comments

> Add, reply to, read, modify, resolve, and delete classic and modern comments on PowerPoint slides.

---
## Comment Modes (Classic and Modern)

There are two comment modes:

- **Classic** — attached only to a position on the slide.
- **Modern** — attached to a position, to a slide item (shape, table, picture, chart, SmartArt, connector, OLE object, or group shape), or to selected text in a slide item. Modern comments also have a status (`Active`, `Resolved`, `Closed`).

From Essential Studio® 2026 Volume 4 (v36.1.28), `slide.Comments.Add(...)` creates **modern** comments by default.

| Presentation | Comment created by `Add` |
|---|---|
| New presentation from `Presentation.Create()` | Modern |
| Opened presentation with no comments | Modern |
| Opened presentation with modern comments | Modern |
| Opened presentation with classic comments (on any slide) | Classic |

- The check covers the whole presentation, including slides that have no comments yet.
- A reply always has the same type as its parent comment.
- To get modern comments in a presentation that has classic comments, call `slide.Comments.Clear()` on every slide first, then add the new comments.

| Feature | Classic | Modern |
|---|---|---|
| Add a comment at a position | ✅ | ✅ |
| Reply, read, modify text/author, delete, `Clear()` | ✅ | ✅ |
| Add a comment to a slide item | ❌ throws `InvalidOperationException` | ✅ |
| Attach a comment to selected text | ❌ throws `InvalidOperationException` | ✅ |
| Read `SlideItem` | n/a | ✅ |
| Resolve with `ModernCommentStatus` | ❌ throws `InvalidOperationException` | ✅ |

---
## Required Usings

```csharp
using Syncfusion.Presentation;
```
---
## Add a Comment

### Minimal Code
```csharp

// Add(x, y, authorName, authorInitials, text, dateTime)
slide.Comments.Add(10, 10, "Author1", "A1", "Can we change the font size to 20?", DateTime.Now);

```

### Placeholders
- `(10, 10)` → Replace with `({x}, {y})` position on the slide
- `"Author1"`, `"A1"` → Replace with author name and initials
- `"Can we change the font size to 20?"` → Replace with comment text

---

## Reply to a Comment

### Minimal Code
```csharp

// Get the parent comment to reply to
IComment comment = slide.Comments[0] as IComment;
// Add(authorName, initials, replyText, dateTime, parentComment)
slide.Comments.Add("Author2", "A2", "Yes, we can change the font size to 20", DateTime.Now, comment);

```

### Placeholders
- `slide.Comments[0]` → Replace `0` with the index of the parent comment to reply to

---

## Add a Comment to a Slide Item (Modern only)

### Minimal Code
```csharp

IShape shape = slide.Shapes.AddTextBox(100, 100, 300, 50);
shape.TextBody.AddParagraph("Review this heading");
// Add(x, y, authorName, authorInitials, text, dateTime, slideItem)
IComment comment = slide.Comments.Add(100, 100, "Author1", "A1", "Please reword this heading.", DateTime.Now, shape);

```

### Placeholders
- `shape` → Replace with any `ISlideItem`: shape, table, picture, chart, SmartArt, connector, OLE object, or group shape (a shape inside a group is also accepted)
- `(100, 100)` → Replace with `({x}, {y})` position in points
- `"Author1"`, `"A1"` → Replace with author name and initials

> **Note:** Throws `InvalidOperationException` when the presentation uses classic comments. See [Comment Modes](#comment-modes-classic-and-modern).

---

## Add a Comment to Selected Text (Modern only)

### Minimal Code
```csharp

IShape shape = slide.Shapes.AddTextBox(100, 100, 300, 50);
shape.TextBody.AddParagraph("Hello Syncfusion customers");
IComment comment = slide.Comments.Add(100, 100, "Author1", "A1", "Check this word.", DateTime.Now, shape);
// Select "Syncfusion" (start 6, length 10)
comment.TextSelectionStart = 6;
comment.TextSelectionLength = 10;

```

### Placeholders
- `TextSelectionStart` → Replace `6` with the 0-based start of the selection (default `-1` = no selection)
- `TextSelectionLength` → Replace `10` with the selection length (default `0`)

> **Notes:**
> - A paragraph break counts as one character.
> - The selected text is not copied into the comment; the comment only points to it.
> - Setting the length to `0`, or the start to `-1`, removes the selection. The comment stays attached to the slide item.
> - A reply returns the selection of its parent comment.
> - Throws `InvalidOperationException` on classic comments.

---

## Read the Slide Item of a Comment (Modern only)

### Minimal Code
```csharp

ISlideItem item = slide.Comments[0].SlideItem;

```

### Placeholders
- `slide.Comments[0]` → Replace `0` with the index of the comment

> **Notes:**
> - Returns `null` when the comment is attached to the slide, or when the item is no longer on the slide.
> - A reply returns the slide item of its parent comment.

---

## Resolve a Comment (Modern only)

### Minimal Code
```csharp

// Open a presentation that has modern comments
slide.Comments[0].ModernCommentStatus = ModernCommentStatus.Resolved;

```

### Placeholders
- `slide.Comments[0]` → Replace `0` with the index of the comment (or any reply in the thread)
- `ModernCommentStatus.Resolved` → Replace with `Active` (open, default) or `Closed`

| Value | Description |
|---|---|
| `Active` | The comment is open. Default. |
| `Resolved` | Marked as resolved in PowerPoint. |
| `Closed` | Removes the comment and all of its replies from the slide. |

> **Notes:**
> - A comment and its replies share one status. Reading or setting the status on a reply applies to the parent comment.
> - Setting `ModernCommentStatus` on a classic comment throws `InvalidOperationException`.

---

## Modify Comment Text

### Minimal Code
```csharp

IComment comment = slide.Comments[0] as IComment;
comment.Text = "The comment text content is changed";

```

### Placeholders
- `slide.Comments[0]` → Replace `0` with the target comment index
- `comment.Text` → Replace with new comment text

---

## Modify Comment Author

### Minimal Code
```csharp

IComment comment = slide.Comments[0] as IComment;
comment.AuthorName = "NewAuthor";

```

### Placeholders
- `"NewAuthor"` → Replace with the desired author name

---

## Delete a Comment by Reference

### Minimal Code
```csharp

IComment comment = slide.Comments[0];
// Removes the comment and all its replies
slide.Comments.Remove(comment);

```

### Placeholders
- `slide.Comments[0]` → Replace `0` with the index of the comment to delete

---

## Delete a Comment by Index

### Minimal Code
```csharp

// Remove by position (index 0 = top-level comment, index 1+ = replies)
slide.Comments.RemoveAt(1);

```

### Placeholders
- `RemoveAt(1)` → Replace `1` with the index of the comment or reply to remove

> **Note:** Comments and replies share a single flat collection per slide. Index 0 is the top-level comment; subsequent indices are replies in order.

---

## Delete All Comments

Works for both classic and modern comments.

### Minimal Code
```csharp

// Removes every comment and reply from the slide
slide.Comments.Clear();

```

### Placeholders
- `slide` → Replace with the slide to clear. Call it on each slide to clear the whole presentation.

> **Tip:** To switch a presentation from classic to modern comments, call `Clear()` on every slide, then add the new comments.

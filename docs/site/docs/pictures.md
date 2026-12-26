---
title: Pictures
---

In step 4, **Replace pictures**, you replace pictures of the template with those your workbook names.

![Step 4 with the column Photo chosen](/img/en/step-4.png)

Click a picture on the slide, then choose the column with the pictures. As with text, you can give several columns, and the first one with a usable picture wins.

## What the cell may hold

- **A link to a picture.** `https://example.com/laura.jpg`. The `https://` can be missing.
- **A Google Drive link.** Share the file so that anyone with the link can view it. For a link to a folder, the first file in it is used.

- **A path on your computer.** `D:\Photos\laura.jpg`. The path has to be complete, and you have to switch on **Allow picture paths on this computer** at the top of the page. It is off so that a workbook from someone else cannot put files of yours on a slide unnoticed.

A picture inserted into the cell in Excel is not read. Use a link or a path.

## Replacement picture

Choose a **Replacement picture** for rows where no column gives a usable one, for example a grey silhouette. Without it, those rows keep the picture of the template. Either way you get a [warning](errors.md#picture-missing) for the row.

## Crops

A photo rarely has the proportions of its place on the slide, so part of it has to go. **Crops** decide which part stays. SlideFiller tries them from the top and uses the first that works.

The default list suits portraits and other photos alike:

1. Put the point between the eyes in the upper third.
2. If the eyes are not found, put the face a little above the middle.
3. If there is no face, keep the part with the most detail. This always works.

You can change, reorder and remove crops, or add one of two kinds.

### Anchor point

The crop holds on to a point and puts it at a fixed place in the frame.

- **Anchor on** chooses the point: a face (whole, or a part such as the nose or an eye), or the picture itself.
- **Anchor** shifts the point from there. 0 and 0 mean no shift.
- **Pivot** is where the point ends up in the frame, from 0 (left or top) to 1 (right or bottom). 0.5 and 0.5 are the middle.

A crop on a face is skipped when no face is found.

### Region

The crop looks for the part worth keeping.

| Type | Keeps |
|---|---|
| **Attention** | What is likely to catch the eye |
| **Entropy** | The part with the most detail |
| **Low** | The left or upper side |
| **High** | The right or lower side |
| **All** | Everything. The picture is stretched to fill the frame, so it may look distorted |

## Quality

Pictures are only cut, never made smaller, and stored without loss. Presentations with many large photos can become large files. The camera, time and place stored in a photo are not copied.

You can limit the size of pictures and the speed of downloads in the [settings](settings.md#network).

## When the network is lost

SlideFiller waits and goes on by itself once the network is back. A picture is only given up when the network works and its link does not.

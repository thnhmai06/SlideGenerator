---
title: Replace pictures
---

In step 4, **Replace pictures**, you replace pictures of the template with those your workbook names. What a cell can hold is described in [Picture cells](prepare-workbook.md#picture-cells).

![Step 4 with the column Photo chosen](/img/en/step-4.png)

The step needs a template. The line of the closed step shows how many pictures are set up.

## Picture on the slide

Click a picture on the slide, or its name in the list **Picture shapes** beside it. Click it again to let it go. Where pictures overlap, click again to reach the one below.

A picture that is set up has a mark. One with a warning has a `!` before its name. Pictures you do not set up stay as they are in the template.

## Picture source

| Part | What it does |
|---|---|
| **Picture column** | The columns with the links or paths. The first one with a usable picture wins. The box works like [the one for text](placeholders.md#columns-of-a-placeholder) |
| **Alternative picture** | A picture on your computer for rows where no column gives a usable one, for example a grey silhouette. Type its path or click **Choose picture** |
| **Remove picture** | Takes the alternative picture away |
| **Clear all** | Removes the columns and the alternative picture of this shape |

Without an alternative picture, those rows keep the picture of the template, uncropped. Either way you get a [warning](errors.md#picture-missing) for the row.

## Crop methods {#crops}

A photo rarely has the proportions of its place on the slide, so part of it has to go. **Crop methods** decide which part stays. They appear once the picture has a column or an alternative picture. SlideFiller tries them from top to bottom and uses the first that works.

The default list suits portraits and other photos alike:

1. **Anchor point · Face · Between the eyes** puts the point between the eyes in the upper third.
2. **Anchor point · Face · Whole face** puts the face a little above the middle, if the eyes are not found.
3. **Region · Entropy** uses an entropy measure, if there is no face. This always works.

| Part | What it does |
|---|---|
| Line of a crop method | Click to open or close its settings |
| Handle ⠿ | Drag to change the order, or press <kbd>Alt</kbd>+<kbd>↑</kbd>, <kbd>↓</kbd> |
| × | Removes the crop method. The last one cannot be removed |
| **+ Add a method** | Adds an **Anchor point** or a **Region** at the end |
| **Reset** | Brings the default list back |

### Anchor point

This method takes a point of the picture and puts it at a fixed place in the frame.

![The settings of an anchor point](/img/en/crop.png)

| Setting | Meaning |
|---|---|
| **Crop type** | Changes the method to a **Region** and back |
| **Anchor to** | **Face**, or **Picture ratio** for a point of the picture itself |
| **Part** | For a face: the whole face, an eye, between the eyes, the nose, the mouth or one of its corners. Left and right are those of the person. You can also click a dot on the drawn face |
| **Anchor** x, y | Shifts the point from there. 0 and 0 mean no shift. 0.5 is half the size of the face or picture; for the eyes it is half the distance between them, and for the mouth half its width |
| **Pivot** x, y | Where the point ends up in the frame, from 0 (left or top) to 1 (right or bottom). 0.5 and 0.5 are the middle |
| Arrow beside x and y | Puts the numbers back |

The frame on the right has the proportions of your picture shape. Drag the blue point in it to set the pivot, or move it with the arrow keys. It snaps to the thirds and the middle. The percentages show how the frame is divided. With **Picture ratio**, a second frame sets the anchor in the same way.

Turning the mouse wheel over a number changes it in steps of 0.05.

A method that needs a face is skipped when no face is found.

### Region

This method looks for the part worth keeping. The example picture shows what each **Region type** does with the proportions of your shape. **Details** opens the code that chooses the part, in the image library libvips, like the link of the same name in the app.

The low coordinate is the left or the top of the picture, the high one the right or the bottom.

| Type | Description | Details |
|---|---|---|
| **Attention** | Looks for features likely to draw human attention. | [Details](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L202-L318) |
| **Entropy** | Uses an entropy measure. | [Details](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L104-L174) |
| **Low** | Positions the crop towards the low coordinate. | [Details](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L358-L362) |
| **High** | Positions the crop towards the high coordinate. | [Details](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L381-L384) |
| **All** | Everything is interesting. The picture is not cropped but stretched to fill the frame. | [Details](https://github.com/libvips/libvips/blob/v8.18.8/libvips/conversion/smartcrop.c#L386-L391) |

## Notices about a picture

| Notice | What to do |
|---|---|
| No chosen worksheet has the assigned columns | Check the names, or choose the right worksheet in step 1 |
| The alternative picture for … was not found | The file was moved or deleted. Choose it again |
| The template slide no longer has the shape … | It was renamed or removed in PowerPoint. Pick the new one in **Move to another shape…**, or click **Remove rule** |

## Quality

Pictures are only cut, never made smaller, and stored without loss. Presentations with many large photos can become large files. The camera, time and place stored in a photo are not copied.

You can limit the size of pictures and the speed of downloads in the [settings](settings.md#network).

## Network loss

SlideFiller waits and goes on by itself once the network is back. A picture is only given up when the network works and its link does not.

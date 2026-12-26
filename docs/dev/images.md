# Images

`SlideFiller.Infrastructure.Images` uses **NetVips** (the Domain's abstract `Image`, implemented by `VipsImage`), loaded via
`IImageLoader.Open(path)`. The crop pipeline is fully in-memory and the result goes straight into
the working folder of the worksheet (`Shape.LinkImage` names the file).

- **A picture keeps its own resolution.** It is cut to the proportions of the shape frame, never made smaller and never
  enlarged. The target size of `ICropper` says the proportions; `InterestOption` also chooses its region on a copy that
  just covers that size.
- `Open` gives an upright 8-bit image in sRGB, or grey: other profiles, CMYK and 16 bit are converted. A file cut off in
  the middle is an error, at the latest when its pixels are read.
- **What goes into the slide** (`PicturePicker`) is always a PNG without metadata (`Image.Encode`), so nothing is compressed
  with loss a second time. When less than one pixel would be cut off, the whole picture is taken and no crop is looked
  for, so a face crop of such a picture succeeds without a face.
- A file that does not open is `Picture.NotAPicture`; one whose pixels cannot be read, or on which no crop finds anything to
  go by, `Picture.CropFailed`. A crop that throws on a readable picture is `Picture.ProcessingFailed`, and the next option has
  its turn. The message of the library goes to the run log on `Debug`, without the path.

- `ICropper.CropAsync(Image, Size targetSize, params RoiOption[] options)` → `Image?` — tries each `RoiOption` in
  order (`AnchorOption` via `IAnchorCropper`, `InterestOption` via `IInterestCropper`) and returns the first that
  succeeds; `null` if none do or `targetSize` is invalid.
- Image data travels as `Stream` (`ReadOnlyShape.OpenImage()`, `Shape.LinkImage(name)`).
- Face detection: `IFaceDetector.DetectAsync` (OpenCV YuNet; returns `DetectedFace` = `Face` + score), pooled via
  `YuNetPool` (generic `Pool<T>`, bounded by
  `Environment.ProcessorCount` — CPU-bound native work; unrelated to `MaxConcurrentWorksheets`).
- Always `using` for `Image`.

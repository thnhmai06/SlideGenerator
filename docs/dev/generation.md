# Slide generation

The code is in `Application.Generation`. How a presentation is written is in [Presentation files](presentation-files.md),
how a picture is cut in [Images](images.md).

## Before a run

`generation.compile` opens every workbook and template of the request once and reports every finding (`Compiler`): one
`CompiledWorksheet` per mapping × worksheet, with the presentation path, the number of rows, the problems that block and the
warnings, and beside them the problems of the whole run (`Generation.NameMissing`, `Generation.NameTaken`).
`generation.run` compiles again, starts nothing when there is a problem (`Generation.CompileFailed`, with both lists),
and else starts one `GenerationRun`. Runs are started one at a time (`Generator`), so two requests cannot take the same
run name or presentation name.

- The presentation is `{saveFolder}/{workbook name}/{worksheet name}{ext}`. Only presentations whose names give the same
  path after forbidden characters are replaced are numbered. A file already there is the warning
  `Presentation.WillOverwrite`, never a reason for a new number.
- A worksheet without rows beside others that have some is a warning and gets no job.
- A run that is `Pending`, `Running`, `Paused` or `Failed` owns its presentation names, because it may go on.
- What can only be found later, such as a workbook that is open in Excel when the job starts, becomes the error of the
  job.

The input of a run (`GenerationInput`) is stored with it, so later changes to a form do not touch it.

## Where a job goes on

`WorksheetJob` counts the slides in its presentation and goes on after them. The first chosen row is slide 1, and nothing
checks this. The count of the file is right, not the stored number.

| Saved state | What exists | What the job does |
|---|---|---|
| nothing | nothing, or an older result | makes slide 1; the first save replaces the older result |
| 9 slides | a file with 9 slides | goes on at 10 |
| 9 slides | a file with 12: it crashed before the state was saved, or the user added some | goes on at 13 |
| 9 slides | a file with 5: the user removed some | goes on at 6 |
| 9 slides | no file | slide 1, logs `Worksheet.StartedOver` |
| 9 slides | a file that cannot be read | fails with a `Template.*` problem about it and leaves it alone |
| any | a file with as many slides as rows, or more | is done |

`WorksheetState.HasFile` tells the job's own file from an older result. It is stored after the older file was emptied and
before the first save, while the undo record already says that there was no file.

A file the user edited in PowerPoint during a pause is taken as it is. Only what a new slide needs is checked
(`Presentation.Accepts`): without its layout the job fails with `Template.Changed`.

It goes on **from a position, not from content**. The workbook and the template are read as they are now, and positions
count after the row filter. With 50 rows instead of 32 it goes on from 10 to 50; with 5 it keeps its 9 slides and is
complete; a row inserted at the top can make a row appear twice. Guessing what the user meant by an edit would be worse
than a rule that fits in one sentence.

## Making the slides

- **Rows are read once.** The columns in use and the selected rows are read into memory and the workbook is closed
  before any slide work.
- **Working folder.** `{WorkingRoot}/{run}/{workbook}/{worksheet}`, each level `Naming.FolderName`; where two
  worksheets of a run give the same folder, the later one is numbered. It holds the pictures that wait for a save,
  `{SHA-256 of the bytes}.png`, and `save.undo` while a save is under way. A picture is written to a temporary file and
  renamed, and equal pictures are one file. The job empties the folder when it starts: what waited there belongs to slides
  that are made again.
- **Holding the file.** `IPresentationStore.Open` keeps the presentation, or the older result, open without sharing until
  the job stops. A file another program holds is `Presentation.Locked`. When a write fails and the save folder is gone or
  cannot be written to, the problem is `Presentation.FolderNotWritable`.
- **What stays.** Pause, stop, failure and crash keep the slides that are saved. A pause, a stop and giving the place up save
  the finished ones first. Stop and delete remove the working folder (`DiscardAsync`) and never the presentation. The folder of the
  run goes with its cache when the run is over or deleted, and a new run starts with both folders of its name empty.
- **Memory.** A run of 3,000 rows with 800 MB of pictures peaks at about 580 MB. `System.GC.ConserveMemory` = 9 gave 450
  MB for a third more time, and was left out for that.
- **A full disk** fails the worksheet with `Daemon.DiskFull` (`DiskFullProblem.Caused` reads the `HResult`). What is
  durable stays, and a resume goes on.
- **The database is never ahead of the file.** `SaveAsync` runs only after a save. The warnings are stored before it
  (`StoreAsync`), so a crash in between loses none; those of slides the file does not have are dropped on resume.
- **When it saves.** A save goes through all slides in memory, so its cost still grows with their number. `SaveClock` waits 20 times
  as long as the last save took, at least 30 seconds and at most 5 minutes. A pause, a stop, giving the place up and the end save at
  once.
- **One slide at a time**: copy the template slide, fill the text (`TextComposer`, on every `TextBox` of the slide, and on
  the speaker notes when `fillNotes` is on), then place the pictures. `ct.ThrowIfCancellationRequested()` is called before each slide.
  A slide interrupted in the middle is dropped.
- **Text.** For each `TextInstruction` the first column with a non-blank cell wins. A cell with an error of Excel counts as
  blank (`Worksheet.GetRowErrors`, by the type of the cell, so a typed `#N/A` is a text). All blank gives empty text and
  one warning a row, `Row.TextsMissing`. The log names columns and error codes, never what a cell holds. A
  placeholder no column is bound to stays as it is written, so a forgotten one is visible.
- **Pictures** (`PicturePicker`). The columns are tried in turn and the first that gives a *usable* picture wins, then the
  fallback, then the template keeps its own. Example: column "Ảnh" has a dead link and "Ảnh cũ" a good one, so the slide
  gets "Ảnh cũ" and no warning. When no column works, blank ones included, all failed attempts are one `Picture.Missing`,
  also when the fallback took its place. A picture never fails a slide. Only a folder of the app that cannot be written
  stops the worksheet (`Daemon.DiskFull`, `Daemon.NotWritable`).
- **Fallbacks and warnings.** What another column or crop makes good is logged as `Information`. What nothing makes good is
  a warning. A failure of the app itself (`Picture.ProcessingFailed`: a crop throws, a native library does not load) is
  always a warning, `Picture.Recovered` when the picture was found another way. There is one warning per picture at most.
- **What a cell may mean** is decided by `ImageSourcePolicy` alone: a full local path (only with `allowLocalPaths`), an
  `http`/`https` URL with a dotted DNS or IP host (a value without `://` gets `https://` first), or nothing usable. The
  fallback picture belongs to the author of the request and is exempt.
- **Warnings** are missing texts, missing pictures, pictures the app failed on, removed links to other slides, and the names the recipe uses that the files do not
  have (`MissingNames`: column, duplicate column, picture shape, placeholder), and nothing else. A missing column counts
  only when the worksheet has none of the columns of its instruction. The compiler and the job share that rule. They
  describe the file as it is: a slide made again is not counted twice, and `WorksheetState.Missing` keeps a name from
  being told twice after a resume.

`ImageCache` is one per run, shared by its jobs, in `Runs/Cache/{run folder name}`. Looking up and downloading a link happen once,
with retries from `Network.Retry` (not for an answer that will not change, such as 404). A link that gave no answer at all is
not remembered: the next row that needs it asks again. At most 4 downloads run at once,
capped by `MaxDownloadBytes`; a file is checked to be a real picture before it gets its final name. `Prefetch` warms the
next 3 rows. The folder is deleted when the run is over.

**A lost network never costs a picture** (`NetworkWatch`). When the retries of a link end without any answer, the servers of
the last 3 pictures, of the last 3 links looked up ahead and `github.com` are asked too: a `HEAD` for the root page, no
redirect followed. An answer, whatever it says, means that the link is broken. Without one the run waits, asks again after 1,
2, 4 … seconds up to `MaxRetryDelay` and shows `WaitingForNetwork`; the stuck link is asked at its own address. When something answers, the
retries start again from zero. The worksheets of a run share one wait, and a pause or a stop leaves it at once.

Downloads share one speed limit, `Network.MaxBytesPerSecond` (0 = unlimited). `CloudClient` asks for it for every part of
a body, so a change applies at once. `BandwidthLimiter` reserves the time each part takes, holds no lock while it waits,
and its wait does not count towards the timeout. The resolved download address of a cloud link may contain a token: it is
never logged, stored or sent.

## The recipe

`Domain.Generation.Recipes.Recipe` is part of the request of a run: a flat list of `Mapping`s, with no graph and no ids.
One `Mapping` is one template slide with its text and image instructions, fed by one or more worksheets. `RowFilter` has a
closed set of shapes (`AllRowFilter`, `IndexRangeFilter`, `PartitionBlockFilter`). The daemon keeps no library of recipes.
An input read from the database goes through `RecipeNormalization`, which turns `null` lists into empty ones.

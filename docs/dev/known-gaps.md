# Known gaps

These limits were checked in the code and are accepted for now. Open an issue before you change one.

- A row inserted or deleted above the saved position during a pause shifts the rest, so a row can appear twice or be
  missing. This is intended (see [Where a job goes on](generation.md#where-a-job-goes-on)).
- After a crash, the slides since the last save are made again, up to 5 minutes of work with a very large file.
- When a run is deleted while the drive with a half saved presentation is away, that save is not undone.
- When a stopped run still has a save to undo and a newer run with the same presentation is cut off in a save too, the
  older undo runs first and can take saved slides of the newer run.
- When the database is deleted as damaged, a save that was cut off at the same moment is not undone.
- A formula saved without its result (some tools write such files) reads as an empty cell; nothing is calculated.
- The names of the series and categories of a chart come from its data sheet and are not filled. The newer chart types
  (waterfall, treemap, funnel and the like) are copied as they are, titles included.
- A filled SmartArt graphic keeps the text sizes and the layout of the template until someone edits it in PowerPoint.
- The slide preview does not draw a SmartArt graphic of a file the daemon made: the Open XML SDK writes absolute part names,
  and Syncfusion looks for relative ones. Both are allowed by the format, and templates from PowerPoint are drawn.
- A name used both as `{{{v}}}` and as a section `{{#v}}` in one text box can still print the name of a .NET type.
- A dot in the name of a placeholder reads a property: `{{{S.T.T}}}` is offered as `S`. A column header with dots needs a
  placeholder without them.
- The password of a workbook is stored in plain text in the database, as part of the input of the run.
- An image URL that points to a private network or the local machine is allowed: `ImageSourcePolicy` checks only the
  scheme and the host shape.
- A full disk is told as `Daemon.DiskFull` only where the daemon writes files of a run; the database and the settings
  still give `Daemon.Failed`.
- StreamJsonRpc sets no message-size limit; the pipe is protected only by `CurrentUserOnly`.
- Installing an update was tried on Linux only, with a package put where the daemon downloads it to.
- Linux has no taskbar progress without an end, and Windows reports a click on a notification only while it is on the screen.

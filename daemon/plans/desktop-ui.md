# What the desktop UI needs from the daemon

The design of the desktop UI is settled in a prototype that runs against a fake daemon. This document lists what the
real daemon must offer before that UI can use it. Each entry says what the interface must give, what it is for and
where the user meets it. How to build it is left open. Nothing here is implemented yet.

- **Need**: what a client must be able to send, read or receive.
- **For**: what the user gets from it.
- **Where**: the place in the UI (labels are quoted in Vietnamese, as shown on screen).
- **Today**: what the daemon does now, read from the code on 2026-12-23.

The UI has three tabs, "Tạo mới", "Tiến độ" and "Kết quả", plus the "Cài đặt" and "Giới thiệu" dialogs. In the two run
tabs, a run (workflow) holds workbooks, a workbook holds files (jobs) and a file holds slides (rows).

A change to a message, a field or an error code updates `PROTOCOL.md` in the same commit. Message names below are the
ones the prototype uses.

## 1. Messages

### 1.1 Requests on many items at once

- **Need**: `workflow.{pause, resume, stop, delete}` take a list of ids and answer an outcome for each.
  `workflow.job.{pause, resume, stop, delete}` do the same for `{workflowId, index}` pairs. Failed items can be deleted.
- **For**: acting on a selection that spans several runs, and on everything at once.
- **Where**: "Tiến độ" and "Kết quả": select mode, "Tạm dừng tất cả", "Dừng tất cả", the buttons on workbook rows.
- **Today**: every request takes one id, the job requests are named `job.*`, and a job cannot be deleted.

### 1.2 An event for every change of state

- **Need**: whatever changes a run or a file sends an event, including deleting a file (`workflow.job.deleted`). Job
  events use the prefix `workflow.job.*`.
- **For**: the UI ignores replies and draws only from events, so two open windows always agree.
- **Where**: everywhere.
- **Today**: `job.statusChanged` and `job.progressed` exist. No event tells that a job was deleted.

### 1.3 A run is started from the form

- **Need**: `generation.start` and `generation.preview` carry the whole recipe, the name, the output type, the save
  folder and `allowLocalPaths`.
- **For**: the user fills in one form and presses "Chạy". There is no library of saved recipes.
- **Where**: "Tạo mới".
- **Today**: both take a `RecipeId`, so the recipe must be stored first.

### 1.4 Messages the UI no longer uses

- **Need**: remove `recipe.*` with its events, storage, export and import, and `workflow.{pauseAll, stopAll,
  deleteFinished}`, which 1.1 replaces.
- **For**: a contract with one way to do each thing.
- **Where**: nowhere in the UI.
- **Today**: all of them exist.

## 2. Tiến độ and Kết quả

### 2.1 Where a file comes from

- **Need**: `JobView` carries its workbook and worksheet.
- **For**: grouping files under their workbook, the tooltips, and searching by workbook or worksheet.
- **Where**: the workbook and file rows, the search box.
- **Today**: `JobView` has the output path only.

### 2.2 Number of warnings

- **Need**: the number of warnings of each file, in `JobView` and in an event when it changes. It survives a restart of
  the daemon.
- **For**: showing ▲ with a count on the file, the workbook and the run without reading every log.
- **Where**: every row of both tabs.
- **Today**: warnings exist only as log lines and as the `Note` of `RowProgressed`.
- **Open**: whether warnings about a whole file (for example parts of the template that are not copied) count too, or
  only pictures.

### 2.3 Why a file failed

- **Need**: the reason of a failed file is still there after the daemon restarts.
- **For**: the user can come back the next day, read the reason, fix it and press "Tiếp tục".
- **Where**: beside "Lỗi" on the file row.
- **Today**: `JobView.Error` is lost on restart and remains only in the log file.

### 2.4 Status of a run

- **Need**: `Running` while a file runs or waits for its turn. `Paused` while some file can still go on, even if another
  failed. `Failed` only when a file failed and none can go on.
- **For**: one failed file must not make the user think that the whole run is dead.
- **Where**: the status of the run, and which tab it is in: a `Failed` run is in "Kết quả".
- **Today**: any failed file makes a run that is not running `Failed`, even with paused files left.

### 2.5 When something ended

- **Need**: `finished` on `JobView` and `WorkflowView`, and in both `statusChanged` events. A file has it when it is
  Complete, Cancelled or Failed; a run also when it is `Failed`. Resuming clears it.
- **For**: what ended is listed newest first, with its time.
- **Where**: the bottom of the lists in "Tiến độ", and all of "Kết quả".
- **Today**: only a run has `Finished`, only for Complete and Cancelled, and `WorkflowStatusChanged` does not carry it.

### 2.6 Order is priority

- **Need**:
  - `order` on `WorkflowView` and `JobView`, kept over a restart. A new run goes last.
  - `workflow.reorder {ids}` and `workflow.job.reorder {id, order}`, with the events `workflow.reordered` and
    `workflow.job.reordered`. The first is also sent when the daemon moves a run by itself.
  - Only what is running, waiting or paused has a place. A failed file keeps its place for when it is resumed; a failed
    run that is resumed goes last.
  - The files at the top get the free places. When there are too few, a lower file gives its place up to a higher one
    and goes on by itself later, from the slides it has already saved.
- **For**: the user decides what is made first by dragging it up.
- **Where**: "Tiến độ": the drag handles of runs, workbooks and files, "Lên trên cùng" and "Xuống dưới cùng".
- **Today**: there is no order, and a running file keeps its place until it ends.

### 2.7 Waiting is not paused

- **Need**: a file that waits for its turn, including one that gave its place up, can be told apart from one the user
  paused. The daemon alone decides which files run and sends an event for each that gains or loses its place.
- **For**: "Đang chờ" goes on by itself, "Tạm dừng" needs the user.
- **Where**: the status of file, workbook and run.
- **Today**: `Pending` means a file that never started, and starting it discards what it had saved.

### 2.8 Number of files at once

- **Need**: a new `MaxConcurrentJobs` applies at once, to running files as well.
- **For**: lowering it frees the computer immediately.
- **Where**: "Cài đặt".
- **Today**: it applies to files that start afterwards.

### 2.9 Slide numbers

- **Need**: events and log lines count records: the header is 0 and the first record is 1.
- **For**: "Slide 1" is the first slide of the file.
- **Where**: the slide rows, "Đến slide", the log.
- **Today**: `RowProgressed.Row` and the log give the row of the worksheet.

### 2.10 A picture that could not be had

- **Need**: such a slide is done with a warning, never failed, whether the fallback picture or the template's was used.
- **For**: a dead link must not look like a lost slide.
- **Where**: the slide rows.
- **Today**: the slide is done in both cases, but when the fallback picture replaces a dead link, `RowProgressed.Note` is
  empty. The warning is only in the log.

## 3. Log

The UI shows a separate log on each level: run, workbook, file, slide and the app itself. The daemon owns what the
lines say.

### 3.1 The level a line belongs to

- **Need**: each entry says whether it belongs to the run, a workbook (and which one), a file or a slide.
- **For**: a line such as "cannot open DiemHK2.xlsx" is shown once, on the workbook, instead of on each of its files.
- **Where**: the "Log" box of each level.
- **Today**: `LogEntry` has `job` and `row`. A line about a workbook cannot be told from a line about the run.

### 3.2 The moment something went on again

- **Need**: an entry that marks that a run, a workbook or a file went on after a pause or a failure, recognizable
  without reading its text.
- **For**: the UI draws "Tiếp tục lúc …" there. Lines of an attempt that failed are dimmed and no longer counted, so an
  error that has been fixed does not look current.
- **Where**: the "Log" box of runs, workbooks and files, and the ▲ and ⊘ counts on it.
- **Today**: only the run logs that it was resumed, as plain text.

### 3.3 Words for the user

- **Need**: lines the user can understand, in Vietnamese. The client must be able to translate them, so an entry gives a
  code and its values beside the text. Working files (`.partial`) are not mentioned.
- **For**: the log is read by people who make slides, not by developers.
- **Where**: every "Log" box.
- **Today**: English sentences, some with internal paths.
- **Before starting**: go through what each level should say, and read the logs of the old versions first: v0 (tags
  `v0.9.0` to `v0.15.1`) and v1 (`v1.0.0` to `v1.1.0`). A slide without problems should say more than its status does.

### 3.4 Reading a part of the log

- **Need**: ask for the log of one file, not only of the whole run.
- **For**: opening a file with thousands of slides stays quick.
- **Where**: opening a file.
- **Today**: `workflow.getLogs {id, after}` returns every line of the run.

## 4. Tạo mới

### 4.1 File types

- **Need**: input is `.xls`, `.xlsx`, `.xltx`, `.xlsb`, `.csv` and `.tsv`; templates are `.pptx` and `.potx`; output is
  `.pptx` or `.ppsx`. Files with macros are no longer accepted.
- **For**: the user can make a file that opens straight into the slide show.
- **Where**: the file pickers and the output type.
- **Today**: macro files are accepted, and the second output type is `.potx`.

### 4.2 Preview of the records that will be used

- **Need**: up to 20 records after the row filter, asked for again when the filter changes.
- **For**: checking that the filter picks the right rows before running.
- **Where**: the data preview of a worksheet.
- **Today**: always the first 20 records, without the filter.

### 4.3 Why a file cannot be read

- **Need**: distinct errors for: not found or not reachable, damaged, locked by another program, password needed, wrong
  password. They apply to workbooks and templates.
- **For**: the UI says what to do, and asks for the password only when one is needed.
- **Where**: the workbook and template boxes.
- **Today**: `WorkbookIdentifier` takes a password, but a failure returns only a message.

### 4.4 Files changed on disk

- **Need**: the last-write time in the summary of a workbook, and `document.getModified {files}` to ask for many at once.
- **For**: reading a workbook again after the user edited it in Excel.
- **Where**: when the window gets the focus, and before "Chạy".
- **Today**: not available.

### 4.5 More checks before a run

- **Need**: `generation.preview` also reports
  - a save folder that cannot be written to (blocks);
  - a fallback picture that does not exist, with its path (warning);
  - a template without any text or picture replacement (blocks);
  - a workbook whose chosen worksheets give no records (blocks).
- **For**: finding the problem before the run instead of in the middle of it.
- **Where**: the list "File sẽ tạo".
- **Today**: `JobProblem` has none of these. A worksheet without records ends complete with no file.
- **Open**: what a single worksheet without records does when its workbook has others with records.

### 4.6 Placeholders without a column

- **Need**: a placeholder that no column is bound to stays in the output as written: `{{ten}}` stays `{{ten}}` and
  `{{{ten}}}` stays `{{{ten}}}`, in shapes and in speaker notes.
- **For**: a forgotten placeholder can be seen in the result instead of vanishing.
- **Where**: "Thay thế Văn bản".
- **Today**: it is replaced by nothing when the slide has other values.

### 4.7 Picture anchors

- **Need**: the anchors left eye, right eye, left corner of the mouth and right corner of the mouth, only if the
  detector gives those points itself.
- **For**: cropping around one side of a face.
- **Where**: the anchor choices of a picture replacement.
- **Today**: `AnchorType` has Image, Face, Eyes, Nose and Mouth.
- **Open**: left and right as the viewer sees them is what the UI shows; it is a proposal.

### 4.8 Behaviour to settle with the user first

- **Several picture columns**: the UI says that the first column with *usable* content wins. The daemon takes the first
  cell that is not empty, and a dead link goes to the fallback picture without trying the next column. Either the daemon
  or the sentence changes.
- **`allowLocalPaths`**: the UI promises pictures already on the computer and local paths. The exact behaviour is not
  agreed.
- **Area "All"**: the picture seems to keep its own proportions and could be stretched in the shape. To be checked.

### 4.9 Slide previews

- **Need**: shapes are listed from back to front, and the PNG is sharp at 300 % zoom.
- **For**: clicking through shapes that lie on top of each other, zooming in and "Lưu ảnh".
- **Where**: the slide preview.
- **Today**: not checked.

## 5. Long runs

- **Need**: the working file is saved by time only, checked after each finished slide. The wait is 20 times as long as
  the last save took, at least 30 seconds and at most 5 minutes. The last slide, a pause and a normal stop of the daemon
  still save at once.
- **For**: a file with thousands of slides does not spend its time on saving, and a crash still loses little.
- **Where**: the speed of a run in "Tiến độ".
- **Today**: every 10 rows or 5 seconds, and each save writes the whole file.
- **Before starting**: measure real save times with 1,000, 10,000 and 50,000 slides.

## 6. Cài đặt and Giới thiệu

### 6.1 Updates

- **Need**: requests to check, download and restart, and events for each state: checking, up to date, available (version,
  date, size, release notes under Mới, Cải thiện and Sửa lỗi), downloading (bytes done and in total), failed, and
  restart required. Also the time of the last check, and a setting `AutoUpdate`, on by default. Downloads use the proxy
  of the settings. The app never restarts by itself.
- **For**: updating from inside the app.
- **Where**: the version part of "Cài đặt".
- **Today**: not available.

### 6.2 Version and folders

- **Need**: `daemon.getInfo {version, releasedAt}` and `daemon.getPaths {data, app, logs}`. Opening a folder is the
  client's work.
- **For**: telling which version runs, and finding the data and the logs.
- **Where**: "Giới thiệu", and "Chẩn đoán" in "Cài đặt".
- **Today**: not available.

### 6.3 Checking settings

- **Need**: `settings.update` refuses values out of range: at least one file at once, a timeout of at least 1, retries and
  retry delay not below 0. For the download size and the speed, 0 means unlimited. `settings.reset` resets
  everything, saves it and sends `settings.changed`.
- **For**: a wrong value is refused with a reason instead of breaking the next run.
- **Where**: "Cài đặt".
- **Today**: resetting already works this way, and the speed limit treats 0 as unlimited. `settings.update` stores what
  it gets without checking it.

## Not needed from the daemon

Opening files and folders, selecting, searching, filtering, stepping through warnings, and folding the log are done by
the client. Blank rows still make a slide each, with no warning.

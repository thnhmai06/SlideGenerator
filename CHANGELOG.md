# Changelog

What users notice in each version. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Changed

- Runs with pictures are faster, and presentations with photos are smaller. The quality of the pictures is the same.
- Runs with text only are faster, the short ones most.
- A workbook with thousands of worksheets opens and scrolls without long stops, and so does searching them in New.
- The pictures of the template's slides are drawn faster, and each appears as soon as it is ready.
- The app needs much less processor time to show a run at work.

## [2.0.0-beta.1]

### Added

- One run can use several workbooks and several template slides.
- Workbooks can also be `.xls`, `.xlsb`, `.xltx`, `.csv` and `.tsv`, and workbooks with a password can be opened.
- Results can be saved as `.ppsx`, which opens as a slide show.
- Placeholders are filled wherever you can type on a slide: also in tables, SmartArt graphics and the titles of charts.
- The speaker notes are kept on every slide, and their placeholders are filled when you ask for it.
- You can choose which rows of a worksheet to use: all of them, a range, or one of several equal parts.
- When no picture link of a row works, a picture you choose for all rows is used.
- A picture can be cropped around the eyes, the nose or the mouth, besides the whole face.
- Before a run starts you see every file it will make and everything that stands in the way, all at once.
- You can change the order of runs and files while they work. What is higher in the list goes first.
- Two windows can be open at the same time and show the same work.
- Each run has a name you give it. A name can be used again once the run of that name is deleted.
- Before a run starts you are told about columns, picture shapes and placeholders your choices name but the files do not have, and about columns with the same header. A column is not reported while another one you chose for the same text or picture is there.
- Results and messages refer to a row by its number in the worksheet, also when only some rows are used.
- A run shows how many rows each worksheet has from the start, also for worksheets that are still waiting.
- Release notes now come with the date and the size of the update.
- The app has a new look.
- What you set up in New is kept when you close the app. Passwords of workbooks are not.
- Closing the window keeps the app in the system tray, on macOS in the Dock, while runs go on. The title of the
  window now shows how far they are, as the taskbar does.
- A notification tells when a run is finished and when something in it goes wrong. Click it to open the run.
- Quitting while runs are at work pauses them and saves what is done, without a question. Resume them the next time.

### Changed

- The app is now called SlideFiller. It was SlideGenerator.
- The app is in English when you open it for the first time. Change the language in Settings.
- A file goes on after its last slide after a pause, an error, a restart or a crash. You can edit it in PowerPoint while it
  is paused. If it was deleted, it is made again from the first slide.
- While a run is paused its workbook is closed, so you can edit it in Excel and then resume. The new content is used from
  the next slide on.
- A presentation is in the save folder under its own name from the first save on and grows there. An older file with the
  same name is replaced at that first save. When you stop or delete a run, the finished slides stay.
- Settings can be changed while files are being made, and a new number of files at a time applies at once.
- Cells are read as Excel shows them, with their date and number formats.
- The app is one portable package, and its data is kept in your user folder, so an update does not touch it.
- Errors say what is wrong and with which file, for example that a workbook is open in another program.
- Pictures keep their own resolution. They are only cut to the shape of their frame, so presentations are larger.
- Pictures are stored as PNG and never compressed with loss again. The camera, the time and the place a photo tells are left out.
- Presentations with many large pictures need much less memory.
- When the network is lost, pictures are not given up: the row waits and goes on by itself once the network is back. Pausing
  and stopping work while it waits.
- A Google Drive folder that cannot be read for a moment is tried again.
- A full disk is reported as such, with what could not be written. Free some space and resume.
- Everything the app stores is in one folder, sorted into `Settings`, `Runs`, `Previews` and `Logs`. Runs and settings of
  earlier builds are not moved there.
- A damaged database no longer stops the app: it is deleted with its runs, and a new one is made. Finished presentations
  stay. A run that cannot be read is left out and the others are there.
- A settings file that cannot be read is no longer overwritten. One with a mistake in it is replaced by the defaults.
- Downloads, logs and unfinished work of runs that no longer exist are removed when the app starts.

### Deprecated

### Removed

- Workbooks with macros (`.xlsm`) are no longer accepted. Save them as `.xlsx` first.
- Runs, settings and exported configurations of SlideGenerator 1.x are not carried over.
- What you set up in New can no longer be exported to a file or imported from one.

### Fixed

- 16-bit, grey and CMYK pictures, and pictures with their own colour profile, keep their colours. A 16-bit picture no
  longer turns white.
- A file that is not a picture and a picture that cannot be cropped are told apart, and the log of the run says why.
- When one way to cut a picture fails, the next one you chose is used. An error of the app is told as that, not as a picture
  that is wrong.
- A cell with an Excel error such as `#N/A` counts as blank: the next column you chose is used, and the error is never
  written on a slide.
- The log says which column each text came from. A text that no column gives stays empty and is counted as a warning.
- A row whose picture columns are all blank is told in the log and counted as a warning.
- When the app cannot write to its own folder the file stops and says so. Allow it and resume.

### Security

- Only your own user account can connect to the part of the app that makes the files. It no longer opens a network port.
- A workbook can point to pictures on your computer only when you allow it for that run.

## Older versions

The notes of SlideGenerator 1.1.0 and earlier are on [GitHub Releases](https://github.com/thnhmai06/SlideFiller/releases).

---
title: Errors and warnings
sidebar_label: Errors and warnings
---

Every message of the app about a file or a run, what it means and what to do. File and worksheet names here are examples; search this page for the rest of the sentence.

A **problem** stops a run from starting. An **error** stops a worksheet during a run. The other worksheets go on, and the slides already made are kept. After you fixed the cause, click **Resume** on the worksheet. A **warning** stops nothing, but a slide may lack something.

## Workbook

### Cannot find Staff.xlsx {#workbook-notfound}

The workbook was moved, renamed or deleted, or it is on a drive that is not connected. Put it back. If you are still setting up the run, you can also remove it and add the file from its new place.

### Staff.xlsx is open in another program {#workbook-locked}

Usually Excel has it open. Close the file there. If it is not open anywhere you can see, a sync or backup program may be busy with it; wait a moment.

### Cannot read Staff.xlsx {#workbook-corrupt}

The file is damaged, or its extension does not match what is in it. Open it in Excel and save it again as `.xlsx`.

### Staff.xlsx needs a password {#workbook-passwordrequired}

In **New**, type the password when the app asks. During a run, the file got a password after the run was set up: remove it, then resume.

### The password of Staff.xlsx is no longer right {#workbook-wrongpassword}

The password was changed after you started the run. Set the old one again and resume, or start a new run.

### Staff.xlsx has no rows to use {#workbook-norows}

No worksheet has rows, or your choice in step 1 leaves none. Check the checkboxes and **Rows to take**. The names of the columns do not count as a row.

## Worksheet

### Cannot find worksheet "Design" in Staff.xlsx {#worksheet-notfound}

The worksheet was renamed or deleted after you set up the run. Give it its old name again.

### The rows chosen in "Design" are not valid {#worksheet-invalidrowfilter}

In **Rows to take**, the first row has to be 1 or more and not after the last. With **Parts**, the number of the part cannot be larger than the number of parts.

### "Design" has no rows to use {#worksheet-norows}

A warning. The worksheet is empty or the range is outside its rows. No file is made for it, and the others are not affected.

### The worksheet has no column "Name" {#worksheet-columnnotfound}

A warning. Steps 3 or 4 name a column this worksheet does not have, and no other column you gave for the same text or picture is there either. The text stays empty, and the picture is the replacement or that of the template. Correct the name in the workbook or choose another column.

### Two columns are named "Name", the first is used {#worksheet-duplicatecolumn}

A warning. Rename one of them if you meant the second.

## Template

### Cannot find template TeamCard.pptx {#template-notfound}

The template was moved, renamed or deleted. Put it back. A run needs it until the last slide is made.

### Template TeamCard.pptx is open in another program {#template-locked}

Close the file in PowerPoint.

### Cannot read template TeamCard.pptx {#template-corrupt}

The file is damaged or not a presentation. Open it in PowerPoint and save it again.

### Template TeamCard.pptx has a password {#template-passwordprotected}

SlideFiller cannot open presentations with a password. Remove it in PowerPoint under **File > Info > Protect Presentation**.

### Template TeamCard.pptx has no slide 3 any more {#template-invalidslide}

The slide you chose was deleted. Restore it, or choose another in step 2.

### Nothing on the template slide would be replaced {#template-nothingtoreplace}

Every slide would be the same. Assign at least one column in step 3 or step 4. If you did, the names may no longer match the slide: look for warnings in those steps.

### The template slide has no picture shape "Photo" {#template-shapenotfound}

A warning. The picture was renamed or removed in the template. Choose the picture again in step 4.

### The template slide has no placeholder "Name" {#template-placeholdernotfound}

A warning. The placeholder was renamed or removed in the template. The text of its column will not show anywhere.

### Template TeamCard.pptx was changed {#template-changed}

The unfinished presentation was started with another version of the template, and new slides no longer fit into it. Bring back the old template and resume, or stop this run and start a new one.

## Presentation

### Design.pptx is open in another program {#presentation-locked}

The file that is being made, or the older one it replaces, is open in PowerPoint. Close it.

### Cannot write to the save folder {#presentation-foldernotwritable}

The folder is on a drive that is not connected, or you may not write to it. Connect the drive or choose a folder in your user folder.

### Design.pptx is also a template of this run {#presentation-overwritesinput}

The run would write over one of its own input files. Choose another save folder.

### Another run is making Design.pptx {#presentation-usedbyanotherrun}

A run that is not over, perhaps paused or failed, writes to the same file. Let it finish, stop it, or choose another save folder.

### Replaces Design.pptx {#presentation-willoverwrite}

A warning. There is a file with this name in the save folder. It is lost as soon as the first slides are saved. Choose another folder to keep it.

### Path too long {#path-too-long}

A warning on Windows. The path has more than 259 characters, and PowerPoint may not open the file. Choose a save folder with a shorter path.

## Pictures

The slide is made all the same, with the next usable column, the replacement picture, or the picture of the template. When another column has a good picture, this is only a note in the log. Otherwise it is a warning.

### … cannot be downloaded {#picture-linkunreachable}

The number behind it, if there is one, is the answer of the website. 404 means that the picture is not there. 401 and 403 mean that you have to sign in or are not allowed. Open the link in a private window of your browser: if you do not see the picture there, SlideFiller cannot get it either. Share files on Google Drive with anyone who has the link. For a path on your computer, it means that the file is missing or cannot be opened.

### … is not a picture {#picture-notapicture}

The link leads to a web page and not to the picture itself, or the cell holds plain text. Use the address of the picture. If the cell holds a path on your computer, switch on **Allow picture paths on this computer**.

### … is too large {#picture-toolarge}

The file is larger than **Largest picture** in the [settings](settings.md#network). Raise the limit or use a smaller file.

### … is not a full path {#picture-pathnotfull}

The cell holds something like `photos\laura.jpg`. Write the whole path, such as `D:\photos\laura.jpg`.

### … cannot be cropped {#picture-cropfailed}

The file is damaged, or none of your crops found anything to go by, such as a face. Add a crop of the kind **Region** at the end of the list; it works for every picture.

### … the app failed while working on it {#picture-processingfailed}

A fault in SlideFiller, not in your picture. If another way was found, the slide has its picture. Please [report it](faq.md#report-a-bug) with the log.

### … replacement picture not found {#picture-fallbacknotfound}

The file you chose as **Replacement picture** is gone. Rows without a usable picture keep that of the template. Choose the file again.

### No picture for "Photo" {#picture-missing}

No column gave a usable picture in this row. The rest of the line says why each one failed, or that the columns are blank.

### Had to use another way to get a picture for "Photo" {#picture-recovered}

The app failed on one way to make the picture and found another. Look at the slide to see whether the picture is all right.

## Text

### No text for 1 placeholder, left empty {#texts-missing}

A warning about a row. All columns of the placeholder are blank there, or hold an Excel error such as `#N/A`. Fill the cell, or add another column as a second choice.

### Removed the links to other slides in the template {#slide-links-removed}

A warning, once per file. The template slide has links or buttons that lead to other slides of the template. Those slides are not in the finished file, so the links are taken off. Links to websites stay.

## Starting a run

### The run has no name {#generation-namemissing}

Type a **Run name** at the top.

### There is already a run named "Staff" {#generation-nametaken}

Choose another name, or delete the old run in Progress or Results. Capital and small letters make no difference.

### Some worksheets cannot be made {#generation-compilefailed}

Something changed since the last check, so the run did not start. Step 5 shows which worksheets are affected and why.

## The app

### Drive C: is full {#daemon-diskfull}

There is no room left for the presentation, or for the pictures waiting to go into it. The app says which. Free some space and resume.

### The app cannot write to its own folder {#daemon-notwritable}

SlideFiller keeps its data in a [folder of your user account](install.md#remove-the-app) and is not allowed to write there. Check the permissions of the folder, and whether a security program blocks the app.

### Something unexpected went wrong {#daemon-failed}

An error nobody foresaw. Resume to try again. If it comes back, copy the log and [report it](faq.md#report-a-bug).

### The app and its service are of different versions {#protocol-unknownmessage}

SlideFiller has a part that works in the background, and it is still the old one after an update. Quit the app, from the tray or on macOS with Cmd+Q, and open it again. If that does not help, restart the computer.

### A setting is out of range {#settings-outofrange}

A number in the settings is too small or too large. The field shows the limit.

### Cannot check for updates {#update-checkfailed}

GitHub cannot be reached. Check your connection and the [proxy](settings.md#network).

### Cannot download the update {#update-downloadfailed}

The connection broke off during the download. Try again in **About**, or [update by hand](updates.md#if-updates-do-not-work).

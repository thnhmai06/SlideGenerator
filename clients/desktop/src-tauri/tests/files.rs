use std::{fs, path::Path, path::PathBuf};

use slidefiller_desktop_lib::files::{self, LOG_CAP};

/// A user folder with one log in it.
fn log(content: &[u8]) -> (tempfile::TempDir, PathBuf) {
    let folder = tempfile::tempdir().unwrap();
    let logs = folder.path().join("Logs/Runs");
    fs::create_dir_all(&logs).unwrap();
    fs::write(logs.join("run.log"), content).unwrap();
    let path = logs.join("run.log");
    (folder, path)
}

fn read(folder: &tempfile::TempDir, path: &Path, from: u64) -> (String, u64) {
    let part = files::read_log(folder.path(), path, from).unwrap();
    (part.text, part.end)
}

#[test]
fn documents_falls_back_to_home() {
    let home = Some(PathBuf::from("/home/u"));

    assert_eq!(
        files::documents(Some("/docs".into()), home.clone()),
        Path::new("/docs")
    );
    assert_eq!(files::documents(None, home), Path::new("/home/u"));
}

#[test]
fn modified_is_null_for_what_cannot_be_reached() {
    let (_folder, path) = log(b"");
    let missing = path.with_file_name("none");

    let times = files::modified(&[path, missing]);

    assert!(times[0].unwrap() > 1_700_000_000_000);
    assert_eq!(times[1], None);
}

#[test]
fn a_preview_is_only_taken_from_the_previews_folder() {
    let folder = tempfile::tempdir().unwrap();
    let previews = folder.path().join("Previews/a");
    fs::create_dir_all(&previews).unwrap();
    fs::write(previews.join("1.png"), "png").unwrap();
    fs::write(folder.path().join("secret"), "s").unwrap();

    assert!(files::preview(folder.path(), &previews.join("1.png")).is_ok());
    for outside in ["Previews/a/../../secret", "secret", "Previews/a/2.png"] {
        assert!(files::preview(folder.path(), &folder.path().join(outside)).is_err());
    }
}

#[test]
fn only_workbooks_and_presentations_are_opened() {
    let folder = tempfile::tempdir().unwrap();
    for name in [
        "a.xls", "a.XLSX", "a.xltx", "a.xlsb", "a.csv", "a.Tsv", "a.pptx", "a.potx", "a.ppsx",
    ] {
        assert!(files::openable(&folder.path().join(name)), "{name}");
    }
    for name in ["a.exe", "a.pptm", "a.xlsm", "xlsx", "a.pptx.sh"] {
        assert!(!files::openable(&folder.path().join(name)), "{name}");
    }
    // Would be taken for an address.
    assert!(!files::openable(Path::new("https://example.com/a.pptx")));
    assert!(!files::openable(Path::new("a.pptx")));
}

#[test]
fn a_log_is_read_to_the_last_whole_line() {
    let (folder, path) = log(b"one\ntwo\nthr");

    assert_eq!(read(&folder, &path, 0), ("one\ntwo\n".into(), 8));
    assert_eq!(read(&folder, &path, 4), ("two\n".into(), 8));
    assert_eq!(read(&folder, &path, 8), (String::new(), 8));
}

#[test]
fn a_log_shorter_than_the_position_is_read_from_the_start() {
    let (folder, path) = log(b"new\n");

    assert_eq!(read(&folder, &path, 900), ("new\n".into(), 4));
}

#[test]
fn a_long_log_is_read_in_parts_cut_at_line_ends() {
    let line = format!("{}\n", "x".repeat(999_999));
    let (folder, path) = log(line.repeat(6).as_bytes());

    let (text, end) = read(&folder, &path, 0);

    assert!(text.len() as u64 <= LOG_CAP);
    assert_eq!((text.len(), end), (4_000_000, 4_000_000));
    assert_eq!(read(&folder, &path, end).1, 6_000_000);
}

#[test]
fn a_line_longer_than_the_cap_comes_whole() {
    let line = format!("{}\n", "x".repeat(LOG_CAP as usize + 10));
    let (folder, path) = log(format!("{line}next\n").as_bytes());

    assert_eq!(read(&folder, &path, 0), (line.clone(), line.len() as u64));
}

#[test]
fn an_unfinished_line_longer_than_the_cap_is_left_for_then() {
    let (folder, path) = log(&vec![b'x'; LOG_CAP as usize + 10]);

    assert_eq!(read(&folder, &path, 0), (String::new(), 0));
}

#[test]
fn a_log_is_only_read_from_the_logs_folder() {
    let (folder, _) = log(b"");
    let outside = folder.path().join("secret.log");
    fs::write(&outside, "s\n").unwrap();

    assert!(files::read_log(folder.path(), &outside, 0).is_err());
    let climbed = folder.path().join("Logs/../secret.log");
    assert!(files::read_log(folder.path(), &climbed, 0).is_err());
}

#[test]
fn browsable_judges_the_real_folder() {
    let folder = tempfile::tempdir().unwrap();
    let program = folder.path().join("Tool.app");
    fs::create_dir_all(program.join("Contents")).unwrap();
    let hidden = program.join("Contents/..");

    assert!(files::browsable(folder.path().parent().unwrap(), true).is_some());
    assert_eq!(files::browsable(&program, true), None);
    assert_eq!(files::browsable(&hidden, true), None);
    assert!(files::browsable(&hidden, false).is_some());
    assert_eq!(files::browsable(&program.join("none"), false), None);
}

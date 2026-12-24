use std::fs;

use serde_json::json;
use slidefiller_desktop_lib::{folder::user_folder, preferences};

#[test]
fn user_folder_with_an_override_is_the_override() {
    let folder = user_folder(Some("/elsewhere".into()), Some("/data".into()));

    assert_eq!(folder, std::path::Path::new("/elsewhere"));
}

#[test]
fn user_folder_without_an_override_is_inside_the_local_data_folder() {
    for unset in [None, Some("".into())] {
        let folder = user_folder(unset, Some("/data".into()));

        assert_eq!(folder, std::path::Path::new("/data").join("SlideFiller"));
    }
}

#[test]
fn load_without_a_file_is_none() {
    let folder = tempfile::tempdir().unwrap();

    assert_eq!(preferences::load(folder.path()), None);
}

#[test]
fn load_of_a_corrupt_file_is_none() {
    let folder = tempfile::tempdir().unwrap();
    let settings = folder.path().join("Settings");
    fs::create_dir(&settings).unwrap();
    fs::write(settings.join("DesktopSettings.json"), "{ \"theme\": ").unwrap();

    assert_eq!(preferences::load(folder.path()), None);
}

#[test]
fn save_then_load_gives_what_was_saved_and_leaves_the_daemon_settings_alone() {
    let folder = tempfile::tempdir().unwrap();
    let settings = folder.path().join("Settings");
    fs::create_dir(&settings).unwrap();
    fs::write(settings.join("UserSettings.json"), "daemon's").unwrap();

    preferences::save(folder.path(), &json!({ "theme": "tối" })).unwrap();
    preferences::save(folder.path(), &json!({ "theme": "sáng" })).unwrap();

    assert_eq!(
        preferences::load(folder.path()),
        Some(json!({ "theme": "sáng" }))
    );
    assert_eq!(
        fs::read_to_string(settings.join("UserSettings.json")).unwrap(),
        "daemon's"
    );
    assert_eq!(fs::read_dir(settings).unwrap().count(), 2);
}

#[test]
fn save_that_fails_leaves_the_old_file() {
    let folder = tempfile::tempdir().unwrap();
    preferences::save(folder.path(), &json!({ "theme": "dark" })).unwrap();
    // A folder where the temporary file goes makes the write fail.
    fs::create_dir(folder.path().join("Settings/DesktopSettings.json.tmp")).unwrap();

    let saved = preferences::save(folder.path(), &json!({ "theme": "light" }));

    assert!(saved.is_err());
    assert_eq!(
        preferences::load(folder.path()),
        Some(json!({ "theme": "dark" }))
    );
}

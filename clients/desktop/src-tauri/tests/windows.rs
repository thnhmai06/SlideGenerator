#![cfg(windows)]

use slidefiller_desktop_lib::windows::register;
use windows_registry::CURRENT_USER;

#[test]
fn the_sender_of_notifications_has_a_name_and_an_icon() {
    let folder = tempfile::tempdir().unwrap();
    let icon = folder.path().join("app").join("icon.png");
    let id = format!("slidefiller.test.{}", std::process::id());

    register(&id, &icon).unwrap();

    let path = format!(r"Software\Classes\AppUserModelId\{id}");
    let key = CURRENT_USER.open(&path).unwrap();
    assert_eq!(key.get_string("DisplayName").unwrap(), "SlideFiller");
    assert_eq!(key.get_string("IconUri").unwrap(), icon.to_string_lossy());
    assert!(icon.exists());
    CURRENT_USER.remove_tree(&path).unwrap();
}

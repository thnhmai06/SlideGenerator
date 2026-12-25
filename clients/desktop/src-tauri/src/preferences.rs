use std::{fs, io::Write, path::Path};

use serde_json::Value;

use crate::folder;

/// The saved preferences in the user folder, or `None` when there are none or they cannot be read.
pub fn load(folder: &Path) -> Option<Value> {
    let file = fs::read(folder.join("Settings/DesktopSettings.json")).ok()?;
    serde_json::from_slice(&file).ok()
}

/// Replaces the saved preferences whole, or leaves the old ones.
pub fn save(folder: &Path, preferences: &Value) -> std::io::Result<()> {
    let settings = folder.join("Settings");
    fs::create_dir_all(&settings)?;
    let temporary = settings.join("DesktopSettings.json.tmp");
    let mut file = fs::File::create(&temporary)?;
    file.write_all(preferences.to_string().as_bytes())?;
    // Without this a power loss can leave the renamed file empty.
    file.sync_all()?;
    drop(file);
    fs::rename(temporary, settings.join("DesktopSettings.json"))
}

/// [`load`] for the page.
#[tauri::command]
pub fn preferences_load() -> Option<Value> {
    load(&folder::current())
}

/// [`save`] for the page. Not `async`, so that saves happen in the order they were asked for.
#[tauri::command]
pub fn preferences_save(preferences: Value) -> Result<(), String> {
    save(&folder::current(), &preferences).map_err(|error| error.to_string())
}

use std::{env, ffi::OsString, path::PathBuf};

/// The SlideFiller folder of the user, the same one the daemon uses.
pub fn current() -> PathBuf {
    user_folder(env::var_os("SLIDEFILLER_USER_PATH"), dirs::data_local_dir())
}

/// `overridden` when it has a value, else `SlideFiller` in the local data folder.
pub fn user_folder(overridden: Option<OsString>, local_data: Option<PathBuf>) -> PathBuf {
    match overridden.filter(|path| !path.is_empty()) {
        Some(path) => path.into(),
        None => local_data.unwrap_or_default().join("SlideFiller"),
    }
}

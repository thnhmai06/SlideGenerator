//! The native side of the SlideFiller desktop app.

use std::{env, sync::Mutex};

use tauri::Manager;

pub mod daemon;
pub mod files;
pub mod folder;
mod peer;
pub mod pipe;
pub mod preferences;

/// Builds the app and runs it until it is closed.
pub fn run() {
    let pipe_override = env::var("SLIDEFILLER_PIPE")
        .ok()
        .filter(|name| !name.is_empty());
    let user = whoami::username().expect("the user has no name");
    let name = pipe::name(pipe_override.clone(), &user);
    let app = env::current_exe().expect("the app has no path");
    let program = daemon::program(env::var_os("SLIDEFILLER_DAEMON"), &app);
    let command = daemon::command(&program, pipe_override.as_deref());
    let launcher = Mutex::new(daemon::Launcher::new(command));
    let pipe = pipe::Pipe::new(pipe::address(&name, env::var_os("TMPDIR")), move || {
        if let Ok(mut launcher) = launcher.lock() {
            launcher.start();
        }
    });

    tauri::Builder::default()
        // Has to be the first plugin.
        .plugin(tauri_plugin_single_instance::init(|app, _, _| {
            if let Some(window) = app.get_webview_window("main") {
                let _ = window.show();
                let _ = window.unminimize();
                let _ = window.set_focus();
            }
        }))
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_opener::init())
        .setup(|app| {
            // The only files the page may load itself. The static scope is empty.
            let previews = folder::current().join("Previews");
            app.asset_protocol_scope().allow_directory(previews, true)?;
            Ok(())
        })
        .manage(pipe)
        .invoke_handler(tauri::generate_handler![
            pipe::pipe_open,
            pipe::pipe_write,
            preferences::preferences_load,
            preferences::preferences_save,
            files::machine,
            files::pick_files,
            files::pick_folder,
            files::save_preview,
            files::files_modified,
            files::open_file,
            files::reveal,
            files::log_read,
        ])
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}

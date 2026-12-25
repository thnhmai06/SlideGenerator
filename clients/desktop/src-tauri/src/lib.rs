//! The native side of the SlideFiller desktop app.

use std::{env, sync::Mutex, time::Duration};

use tauri::{Manager, RunEvent, webview::PageLoadEvent};
use velopack::VelopackApp;

pub mod daemon;
pub mod files;
pub mod folder;
#[cfg(target_os = "linux")]
pub mod linux;
mod peer;
pub mod pipe;
pub mod preferences;
pub mod shell;
#[cfg(windows)]
pub mod windows;

/// How long the end of the app waits until the daemon has heard of it.
const LAST_PATIENCE: Duration = Duration::from_secs(2);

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
    let lock = daemon::lock_file(dirs::data_local_dir(), &name);
    let context = tauri::generate_context!();
    #[cfg(not(target_os = "macos"))]
    let identifier = context.config().identifier.clone();

    // May end this process and start the next version. That replaces the files of the daemon too, so a waiting update
    // stays where it is while one runs, for example when the app is opened again from the menu.
    let updates = VelopackApp::build().set_auto_apply_on_startup(!daemon::is_held(&lock));
    #[cfg(windows)]
    let updates = updates.set_app_user_model_id(&identifier);
    { updates }.run();
    let launcher = Mutex::new(daemon::Launcher::new(command));
    let pipe = pipe::Pipe::new(pipe::address(&name, env::var_os("TMPDIR")), move || {
        if let Ok(mut launcher) = launcher.lock() {
            launcher.start();
        }
    });

    // The desktop finds the entry of a window, with its icon, by this name.
    #[cfg(target_os = "linux")]
    glib::set_prgname(Some(identifier.as_str()));

    let builder = tauri::Builder::default();
    #[cfg(target_os = "macos")]
    let builder = builder.menu(shell::menu_bar);
    builder
        // Has to be the first plugin.
        .plugin(tauri_plugin_single_instance::init(|app, _, _| {
            shell::bring_up(app);
        }))
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_notification::init())
        .plugin(tauri_plugin_opener::init())
        .setup(|app| {
            // The only files the page may load itself. The static scope is empty.
            let previews = folder::current().join("Previews");
            app.asset_protocol_scope().allow_directory(previews, true)?;
            shell::set_up(app.handle());
            #[cfg(target_os = "linux")]
            if let (Some(app_image), Some(data)) = (env::var_os("APPIMAGE"), dirs::data_dir()) {
                let identifier = &app.config().identifier;
                let _ = linux::install_entry(&data, identifier, app_image.as_ref());
            }
            #[cfg(windows)]
            if let Some(data) = dirs::data_local_dir() {
                let identifier = &app.config().identifier;
                let icon = data.join(identifier).join("icon.png");
                let _ = windows::register(identifier, &icon);
            }
            Ok(())
        })
        .on_page_load(|webview, load| {
            if load.event() == PageLoadEvent::Started {
                webview.state::<shell::Shell>().forget();
            }
        })
        .on_menu_event(shell::on_menu_event)
        .on_window_event(shell::on_window_event)
        .manage(pipe)
        .manage(daemon::Lock(lock))
        .manage(shell::Shell::default())
        .invoke_handler(tauri::generate_handler![
            pipe::pipe_open,
            pipe::pipe_write,
            pipe::pipe_release,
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
            shell::shell_listen,
            shell::shell_title,
            shell::shell_progress,
            shell::shell_tray,
            shell::shell_notify,
            shell::shell_show,
            shell::shell_hide,
            shell::shell_open_page,
            shell::shell_quit,
        ])
        .build(context)
        .expect("error while building tauri application")
        .run(|app, event| match event {
            // The page has stopped the daemon before, except when the app ends without it: Quit in the Dock of macOS.
            RunEvent::Exit => app.state::<pipe::Pipe>().stop_daemon(LAST_PATIENCE),
            // A press on the icon in the Dock.
            #[cfg(target_os = "macos")]
            RunEvent::Reopen { .. } => shell::bring_up(app),
            _ => {}
        });
}

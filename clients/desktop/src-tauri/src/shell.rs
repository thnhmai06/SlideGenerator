//! What the app shows outside its page: the window's title, the taskbar, the tray and the notifications. The page decides
//! what they say; this side only shows it and tells the page what the user did.

use std::{sync::Mutex, time::Duration};

use serde::{Deserialize, Serialize};
use tauri::{
    AppHandle, Manager, State, WebviewWindow, Window, WindowEvent, Wry,
    ipc::Channel,
    menu::{Menu, MenuEvent, MenuItem, PredefinedMenuItem},
    tray::{MouseButton, MouseButtonState, TrayIcon, TrayIconBuilder, TrayIconEvent},
};
use tauri_plugin_notification::NotificationExt;
use tauri_plugin_opener::OpenerExt;

use crate::daemon;
#[cfg(target_os = "linux")]
use crate::linux;

/// How long a restart waits for the daemon to save what it has.
const PATIENCE: Duration = Duration::from_secs(60);
/// The item that a press on the tray icon itself chooses.
const SHOW: &str = "show";
/// The item that ends the app.
const QUIT: &str = "quit";
/// Where a notification carries what the page calls it.
const NOTICE: &str = "notice";

/// What the page hears of the user.
#[derive(Clone, Serialize)]
#[serde(tag = "type", rename_all = "camelCase")]
pub enum ShellMessage {
    Closing,
    Chosen {
        id: String,
    },
    Opened {
        id: String,
    },
    /// The desktop of Linux shows a tray only now: an app that starts with the session can be there first.
    #[cfg(target_os = "linux")]
    TrayCame,
}

#[derive(Deserialize)]
pub struct Progress {
    /// From 0 to 1, or `None` while the end is not known.
    part: Option<f64>,
}

#[derive(Deserialize)]
pub struct Tray {
    tooltip: String,
    groups: Vec<Vec<Item>>,
}

#[derive(Deserialize, PartialEq)]
struct Item {
    id: String,
    label: String,
}

#[derive(Deserialize)]
pub struct Notice {
    id: String,
    title: String,
    body: String,
}

/// What the shell remembers between two calls of the page.
#[derive(Default)]
pub struct Shell {
    listener: Mutex<Option<Channel<ShellMessage>>>,
    /// With the menu it has, so that an open one is not replaced when only the progress changed.
    tray: Mutex<Option<(TrayIcon, Vec<Vec<Item>>)>>,
}

impl Shell {
    /// Tells the page, and says whether one listens.
    fn tell(&self, message: ShellMessage) -> bool {
        self.listener
            .lock()
            .is_ok_and(|listener| listener.as_ref().is_some_and(|to| to.send(message).is_ok()))
    }

    /// Forgets the page: another one is about to load, and until it listens the window closes by itself.
    pub fn forget(&self) {
        if let Ok(mut listener) = self.listener.lock() {
            *listener = None;
        }
    }
}

/// Leaves what an item of the tray or of the menu bar does to the page.
pub fn on_menu_event(app: &AppHandle, event: MenuEvent) {
    let id = event.id.0;
    let quits = id == QUIT;
    if !app.state::<Shell>().tell(ShellMessage::Chosen { id }) && quits {
        app.exit(0);
    }
}

/// The menu bar of macOS, where quitting is left to the page as in the tray: the usual item ends the app at once.
#[cfg(target_os = "macos")]
pub fn menu_bar(app: &AppHandle) -> tauri::Result<Menu<Wry>> {
    let menu = Menu::default(app)?;
    if let Some(first) = menu.items()?.first().and_then(|item| item.as_submenu())
        && let Some(last) = first.items()?.len().checked_sub(1)
    {
        first.remove_at(last)?;
        let label = format!("Quit {}", app.package_info().name);
        first.append(&MenuItem::with_id(app, QUIT, label, true, Some("Cmd+Q"))?)?;
    }
    Ok(menu)
}

/// Reports the clicks on notifications. Has to run before the first one is shown.
pub fn set_up(app: &AppHandle) {
    let to = app.clone();
    let _ = app.notification().on_action(move |action| {
        let id = action
            .notification()
            .and_then(|notification| notification.extra().get(NOTICE))
            .and_then(|id| id.as_str());
        if let Some(id) = id {
            to.state::<Shell>()
                .tell(ShellMessage::Opened { id: id.into() });
        }
    });
}

/// Leaves the closing of the window to the page while one listens.
pub fn on_window_event(window: &Window, event: &WindowEvent) {
    if let WindowEvent::CloseRequested { api, .. } = event
        && window.state::<Shell>().tell(ShellMessage::Closing)
    {
        api.prevent_close();
    }
}

/// Brings the window to the front, for a second start of the app or a press on its icon.
pub fn bring_up(app: &AppHandle) {
    if let Some(window) = app.get_webview_window("main") {
        show(&window);
    }
    app.state::<Shell>()
        .tell(ShellMessage::Chosen { id: SHOW.into() });
}

fn show(window: &WebviewWindow) {
    let _ = window.show();
    let _ = window.unminimize();
    let _ = window.set_focus();
}

/// Whether a hidden window can be opened again: from a tray, or from the Dock of macOS.
pub fn has_tray() -> bool {
    #[cfg(target_os = "linux")]
    return linux::has_tray();
    #[cfg(not(target_os = "linux"))]
    true
}

/// The address as it is opened: `https` and nothing else.
pub fn page_address(address: &str) -> Option<String> {
    let url = tauri::Url::parse(address).ok()?;
    (url.scheme() == "https" && url.has_host()).then(|| url.into())
}

/// The text of a notification as the system reads it: on Linux as markup, and a file name may hold any of its signs.
pub fn notice_text(text: &str) -> String {
    if cfg!(target_os = "linux") {
        text.replace('&', "&amp;")
            .replace('<', "&lt;")
            .replace('>', "&gt;")
    } else {
        text.into()
    }
}

// #region Commands of the page

#[tauri::command]
pub fn shell_listen(app: AppHandle, shell: State<'_, Shell>, channel: Channel<ShellMessage>) {
    if let Ok(mut listener) = shell.listener.lock() {
        *listener = Some(channel);
    }
    #[cfg(target_os = "linux")]
    linux::when_tray_comes(move || {
        app.state::<Shell>().tell(ShellMessage::TrayCame);
    });
    #[cfg(not(target_os = "linux"))]
    let _ = app;
}

#[tauri::command]
pub fn shell_title(window: WebviewWindow, title: String) -> tauri::Result<()> {
    window.set_title(&title)
}

#[tauri::command]
pub fn shell_progress(
    app: AppHandle,
    window: WebviewWindow,
    progress: Option<Progress>,
) -> tauri::Result<()> {
    #[cfg(target_os = "linux")]
    {
        // The launcher of Linux knows no progress without an end.
        let _ = window;
        let part = progress.and_then(|progress| progress.part);
        linux::set_progress(&app.config().identifier, part);
        Ok(())
    }
    #[cfg(not(target_os = "linux"))]
    {
        let _ = app;
        use tauri::window::{ProgressBarState, ProgressBarStatus};
        let (status, part) = match progress {
            None => (ProgressBarStatus::None, None),
            Some(Progress { part: None }) => (ProgressBarStatus::Indeterminate, None),
            Some(Progress { part }) => (ProgressBarStatus::Normal, part),
        };
        window.set_progress_bar(ProgressBarState {
            status: Some(status),
            progress: part.map(|part| (part.clamp(0.0, 1.0) * 100.0).round() as u64),
        })
    }
}

/// Not `async`: menus are made on the main thread, where such a command runs.
#[tauri::command]
pub fn shell_tray(app: AppHandle, shell: State<'_, Shell>, tray: Tray) -> tauri::Result<()> {
    let Ok(mut current) = shell.tray.lock() else {
        return Ok(());
    };
    if let Some((icon, groups)) = current.as_mut() {
        if *groups != tray.groups {
            icon.set_menu(Some(menu(&app, &tray.groups)?))?;
            *groups = tray.groups;
        }
        return icon.set_tooltip(Some(tray.tooltip));
    }
    let menu = menu(&app, &tray.groups)?;
    let mut builder = TrayIconBuilder::with_id("main")
        .menu(&menu)
        .tooltip(tray.tooltip)
        .show_menu_on_left_click(false)
        .on_tray_icon_event(|icon, event| {
            if let TrayIconEvent::Click {
                button: MouseButton::Left,
                button_state: MouseButtonState::Up,
                ..
            } = event
            {
                bring_up(icon.app_handle());
            }
        });
    if let Some(image) = app.default_window_icon() {
        builder = builder.icon(image.clone());
    }
    *current = Some((builder.build(&app)?, tray.groups));
    Ok(())
}

fn menu(app: &AppHandle, groups: &[Vec<Item>]) -> tauri::Result<Menu<Wry>> {
    let menu = Menu::new(app)?;
    for (index, group) in groups.iter().enumerate() {
        if index > 0 {
            menu.append(&PredefinedMenuItem::separator(app)?)?;
        }
        for Item { id, label } in group {
            menu.append(&MenuItem::with_id(app, id, label, true, None::<&str>)?)?;
        }
    }
    Ok(menu)
}

#[tauri::command]
pub fn shell_notify(app: AppHandle, notice: Notice) -> Result<(), String> {
    let builder = app
        .notification()
        .builder()
        .title(notice.title)
        .body(notice_text(&notice.body))
        .extra(NOTICE, notice.id);
    // By the name that the entry of the app has its icon under.
    #[cfg(target_os = "linux")]
    let builder = builder.icon(app.config().identifier.as_str());
    builder.show().map_err(|error| error.to_string())
}

#[tauri::command]
pub fn shell_show(window: WebviewWindow) {
    show(&window);
}

#[tauri::command]
pub fn shell_hide(window: WebviewWindow) -> tauri::Result<()> {
    window.hide()
}

#[tauri::command]
pub async fn shell_open_page(app: AppHandle, address: String) -> Result<(), String> {
    let address = page_address(&address).ok_or("not an https address")?;
    app.opener()
        .open_url(address, None::<&str>)
        .map_err(|error| error.to_string())
}

/// Ends the app. To start it again, the daemon has to be gone: an update replaces its files, and a daemon that is started
/// beside one that still runs gives up at once.
#[tauri::command]
pub async fn shell_quit(
    app: AppHandle,
    lock: State<'_, daemon::Lock>,
    restart: bool,
) -> Result<(), String> {
    if !restart {
        app.exit(0);
        return Ok(());
    }
    let lock = lock.0.clone();
    let _ =
        tauri::async_runtime::spawn_blocking(move || daemon::wait_for_exit(&lock, PATIENCE)).await;
    app.request_restart();
    Ok(())
}

// #endregion

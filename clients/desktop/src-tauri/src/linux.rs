//! What the desktop of Linux needs beyond Tauri: the progress on the taskbar and the entry that the taskbar finds the
//! app by.

use std::{
    collections::HashMap,
    fs, io,
    path::{Path, PathBuf},
    sync::OnceLock,
    thread,
};

use zbus::{
    blocking::{Connection, fdo::DBusProxy},
    zvariant::Value,
};

/// Kept open: a taskbar drops the progress of a program that leaves the bus.
fn bus() -> Option<&'static Connection> {
    static BUS: OnceLock<Option<Connection>> = OnceLock::new();
    BUS.get_or_init(|| Connection::session().ok()).as_ref()
}

/// The name on the bus of what shows the tray icons.
const TRAY: &str = "org.kde.StatusNotifierWatcher";

/// Whether something on this desktop shows tray icons. GNOME without its extension does not.
pub fn has_tray() -> bool {
    let answer = bus().and_then(|bus| {
        bus.call_method(
            Some("org.freedesktop.DBus"),
            "/org/freedesktop/DBus",
            Some("org.freedesktop.DBus"),
            "NameHasOwner",
            &TRAY,
        )
        .ok()
    });
    answer.is_some_and(|reply| reply.body().deserialize().unwrap_or(false))
}

/// Calls `tell` once something shows tray icons. Does nothing when it already does.
pub fn when_tray_comes(tell: impl FnOnce() + Send + 'static) {
    if has_tray() {
        return;
    }
    thread::spawn(move || {
        let Some(proxy) = bus().and_then(|bus| DBusProxy::new(bus).ok()) else {
            return;
        };
        let Ok(mut owners) = proxy.receive_name_owner_changed_with_args(&[(0, TRAY)]) else {
            return;
        };
        // It may have come before the listening started.
        while !has_tray() {
            if owners.next().is_none() {
                return;
            }
        }
        tell();
    });
}

/// Shows `part` of 1 on the app's icon in the taskbar, or nothing.
pub fn set_progress(identifier: &str, part: Option<f64>) {
    let entry = format!("application://{identifier}.desktop");
    let state = HashMap::from([
        (
            "progress",
            Value::from(part.unwrap_or_default().clamp(0.0, 1.0)),
        ),
        ("progress-visible", Value::from(part.is_some())),
    ]);
    if let Some(bus) = bus() {
        let _ = bus.emit_signal(
            None::<&str>,
            "/com/canonical/unity/launcherentry/slidefiller",
            "com.canonical.Unity.LauncherEntry",
            "Update",
            &(entry, state),
        );
    }
}

/// Puts the app in the menu of the desktop. The taskbar needs this entry to show the icon and the progress, and an
/// AppImage has no installer that would make it. It is written again when the AppImage was moved.
pub fn install_entry(data: &Path, identifier: &str, app_image: &Path) -> io::Result<()> {
    let icon = data.join(format!("icons/hicolor/128x128/apps/{identifier}.png"));
    write_new(&icon, include_bytes!("../icons/128x128.png"))?;
    let entry: PathBuf = data.join(format!("applications/{identifier}.desktop"));
    write_new(&entry, desktop_entry(identifier, app_image).as_bytes())
}

fn write_new(path: &Path, content: &[u8]) -> io::Result<()> {
    if fs::read(path).is_ok_and(|now| now == content) {
        return Ok(());
    }
    if let Some(folder) = path.parent() {
        fs::create_dir_all(folder)?;
    }
    fs::write(path, content)
}

/// `TryExec` hides the entry once the AppImage is gone.
fn desktop_entry(identifier: &str, app_image: &Path) -> String {
    let path = app_image.to_string_lossy();
    // In quotes four signs need a backslash, which the file format itself doubles; % starts a field code.
    let mut quoted = String::new();
    for sign in path.chars() {
        match sign {
            '"' | '`' | '$' | '\\' => {
                quoted.extend(["\\\\", if sign == '\\' { "\\\\" } else { "" }])
            }
            '%' => quoted.push('%'),
            _ => {}
        }
        if sign != '\\' {
            quoted.push(sign);
        }
    }
    let plain = path.replace('\\', "\\\\");
    format!(
        "[Desktop Entry]\nType=Application\nName=SlideFiller\nExec=\"{quoted}\"\nTryExec={plain}\nIcon={identifier}\n\
         StartupWMClass={identifier}\nCategories=Office;Presentation;\nTerminal=false\n"
    )
}

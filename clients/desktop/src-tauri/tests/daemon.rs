use std::{
    fs::OpenOptions,
    path::Path,
    thread,
    time::{Duration, Instant},
};

use slidefiller_desktop_lib::daemon::{self, Launcher};

#[test]
fn program_is_beside_the_app_unless_overridden() {
    let app = Path::new("/opt/app/SlideFiller");
    let name = format!("SlideFiller{}", std::env::consts::EXE_SUFFIX);

    assert_eq!(
        daemon::program(None, app),
        Path::new("/opt/app/daemon").join(&name)
    );
    assert_eq!(
        daemon::program(Some("".into()), app),
        Path::new("/opt/app/daemon").join(&name)
    );
    assert_eq!(daemon::program(Some("/x/d".into()), app), Path::new("/x/d"));
}

#[test]
fn command_names_the_pipe_only_when_one_is_given() {
    let args = |pipe| {
        daemon::command(Path::new("d"), pipe)
            .get_args()
            .map(|arg| arg.to_string_lossy().into_owned())
            .collect::<Vec<_>>()
    };

    assert_eq!(args(None), ["serve"]);
    assert_eq!(args(Some("p")), ["serve", "--pipe", "p"]);
}

#[test]
fn start_again_at_once_starts_no_second_daemon() {
    // The test binary itself: a program that exists everywhere and ends at once for unknown arguments.
    let program = std::env::current_exe().unwrap();
    let mut launcher = Launcher::new(daemon::command(&program, None));

    launcher.start();
    let first = launcher.pid();
    launcher.start();

    assert!(first.is_some());
    assert_eq!(launcher.pid(), first);
}

#[test]
fn the_lock_is_waited_for_until_the_daemon_lets_it_go() {
    let folder = tempfile::tempdir().unwrap();
    let path = daemon::lock_file(Some(folder.path().into()), "P");
    assert!(path.ends_with("SlideFiller/P.lock"));
    std::fs::create_dir_all(path.parent().unwrap()).unwrap();

    // No daemon ever ran.
    assert!(!daemon::is_held(&path));
    let start = Instant::now();
    daemon::wait_for_exit(&path, Duration::from_secs(20));
    assert!(start.elapsed() < Duration::from_secs(5));

    let mut options = OpenOptions::new();
    options.write(true).create(true);
    #[cfg(windows)]
    std::os::windows::fs::OpenOptionsExt::share_mode(&mut options, 0);
    let held = options.open(&path).unwrap();
    #[cfg(unix)]
    held.lock().unwrap();
    assert!(daemon::is_held(&path));

    let short = Duration::from_millis(300);
    let start = Instant::now();
    daemon::wait_for_exit(&path, short);
    assert!(start.elapsed() >= short, "it gives up in the end");

    let start = Instant::now();
    let holder = thread::spawn(move || {
        thread::sleep(Duration::from_millis(400));
        drop(held);
    });
    daemon::wait_for_exit(&path, Duration::from_secs(20));
    assert!(start.elapsed() >= Duration::from_millis(400));
    assert!(start.elapsed() < Duration::from_secs(10));
    holder.join().unwrap();
}

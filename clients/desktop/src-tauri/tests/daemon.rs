use std::path::Path;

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

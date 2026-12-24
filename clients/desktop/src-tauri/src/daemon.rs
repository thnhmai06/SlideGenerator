use std::{
    ffi::OsString,
    fs::{File, OpenOptions},
    io,
    path::{Path, PathBuf},
    process::{Command, Stdio},
    thread::{self, JoinHandle},
    time::{Duration, Instant},
};

const RESTART_DELAY: Duration = Duration::from_secs(2);

/// The daemon's program: `overridden` when it has a value, else the one shipped beside the app's executable.
pub fn program(overridden: Option<OsString>, app: &Path) -> PathBuf {
    match overridden.filter(|path| !path.is_empty()) {
        Some(path) => path.into(),
        None => app
            .with_file_name("daemon")
            .join(format!("SlideFiller{}", std::env::consts::EXE_SUFFIX)),
    }
}

/// How the daemon is started: detached from the app and its terminal.
pub fn command(program: &Path, pipe: Option<&str>) -> Command {
    let mut command = Command::new(program);
    command.arg("serve");
    if let Some(pipe) = pipe {
        command.args(["--pipe", pipe]);
    }
    command
        .stdin(Stdio::null())
        .stdout(Stdio::null())
        .stderr(Stdio::null());
    // Its own process group, so that Ctrl+C in the app's terminal does not stop it.
    #[cfg(unix)]
    std::os::unix::process::CommandExt::process_group(&mut command, 0);
    #[cfg(windows)]
    {
        const CREATE_NO_WINDOW: u32 = 0x0800_0000;
        std::os::windows::process::CommandExt::creation_flags(&mut command, CREATE_NO_WINDOW);
    }
    command
}

/// Starts the daemon, never more than one of its own at a time.
pub struct Launcher {
    command: Command,
    started: Option<Instant>,
    /// The process id, and the thread that waits for the process so that no zombie stays.
    child: Option<(u32, JoinHandle<()>)>,
    reported: bool,
}

impl Launcher {
    /// `command` as made by [`command`].
    pub fn new(command: Command) -> Self {
        Self {
            command,
            started: None,
            child: None,
            reported: false,
        }
    }

    /// Starts the daemon unless the one started before still runs or the last start was just now.
    pub fn start(&mut self) {
        if self.running() || self.started.is_some_and(|at| at.elapsed() < RESTART_DELAY) {
            return;
        }
        self.started = Some(Instant::now());
        match self.command.spawn() {
            Ok(mut child) => {
                let pid = child.id();
                let reaper = thread::spawn(move || {
                    let _ = child.wait();
                });
                self.child = Some((pid, reaper));
            }
            Err(error) if !self.reported => {
                self.reported = true;
                let program = Path::new(self.command.get_program()).display();
                eprintln!("cannot start the daemon {program}: {error}");
            }
            Err(_) => {}
        }
    }

    /// The id of the last process started.
    pub fn pid(&self) -> Option<u32> {
        self.child.as_ref().map(|(pid, _)| *pid)
    }

    /// Whether the last process started still runs.
    pub fn running(&self) -> bool {
        self.child
            .as_ref()
            .is_some_and(|(_, reaper)| !reaper.is_finished())
    }
}

/// The lock file of the daemon this app talks to, kept for the restart.
pub struct Lock(pub PathBuf);

/// The file a daemon on that pipe holds open for as long as it runs.
pub fn lock_file(local_data: Option<PathBuf>, pipe: &str) -> PathBuf {
    local_data
        .unwrap_or_default()
        .join("SlideFiller")
        .join(format!("{pipe}.lock"))
}

/// Waits until no daemon holds `lock`, for at most `patience`. It disconnects its clients before it has saved everything,
/// so a lost connection does not say that it is gone.
pub fn wait_for_exit(lock: &Path, patience: Duration) {
    let start = Instant::now();
    while is_held(lock) && start.elapsed() < patience {
        thread::sleep(Duration::from_millis(100));
    }
}

/// Whether a daemon runs. .NET opens the file with `FileShare.None`: a sharing mode on Windows and `flock` elsewhere.
pub fn is_held(lock: &Path) -> bool {
    let mut options = OpenOptions::new();
    options.read(true);
    #[cfg(windows)]
    std::os::windows::fs::OpenOptionsExt::share_mode(&mut options, 0);
    match options.open(lock) {
        Ok(file) => cfg!(unix) && File::try_lock(&file).is_err(),
        Err(error) => error.kind() != io::ErrorKind::NotFound,
    }
}

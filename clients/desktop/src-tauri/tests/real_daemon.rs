//! Runs against a built daemon named by `SLIDEFILLER_DAEMON`, and passes without doing anything when it is not set.

use std::{
    env,
    path::Path,
    process::Command,
    sync::{
        Arc, Mutex,
        atomic::{AtomicBool, Ordering},
    },
    time::Duration,
};

use serde_json::{Value, json};
use slidefiller_desktop_lib::{
    daemon::{self, Launcher},
    pipe::{self, Pipe, PipeMessage},
};
use tokio::{
    sync::mpsc::{UnboundedReceiver, unbounded_channel},
    time::{sleep, timeout},
};

const PATIENCE: Duration = Duration::from_secs(60);

/// Leaves no daemon behind, also when the test fails.
struct Started {
    launcher: Arc<Mutex<Launcher>>,
    stopping: Arc<AtomicBool>,
}

impl Started {
    fn running(&self) -> Option<u32> {
        let launcher = self.launcher.lock().unwrap();
        launcher.pid().filter(|_| launcher.running())
    }
}

impl Drop for Started {
    fn drop(&mut self) {
        self.stopping.store(true, Ordering::SeqCst);
        if let Some(pid) = self.running() {
            kill(pid);
        }
    }
}

fn kill(pid: u32) {
    let mut command = if cfg!(windows) {
        let mut command = Command::new("taskkill");
        command.args(["/F", "/PID"]);
        command
    } else {
        let mut command = Command::new("kill");
        command.arg("-9");
        command
    };
    assert!(command.arg(pid.to_string()).status().unwrap().success());
}

async fn next(events: &mut UnboundedReceiver<PipeMessage>) -> PipeMessage {
    timeout(PATIENCE, events.recv()).await.unwrap().unwrap()
}

async fn call(
    pipe: &Pipe,
    events: &mut UnboundedReceiver<PipeMessage>,
    id: u32,
    name: &str,
) -> Value {
    let request = json!({ "jsonrpc": "2.0", "id": id, "method": "send", "params": [name, {}] });
    pipe.write(request.to_string());
    loop {
        match next(events).await {
            PipeMessage::Received { messages } => {
                for message in messages {
                    let answer: Value = serde_json::from_str(&message).unwrap();
                    if answer["id"] == id {
                        return answer;
                    }
                }
            }
            other => panic!("expected an answer, got {other:?}"),
        }
    }
}

#[tokio::test(flavor = "multi_thread")]
async fn daemon_is_started_answers_and_is_started_again_after_it_dies() {
    let Some(program) = env::var_os("SLIDEFILLER_DAEMON") else {
        eprintln!("skipped: SLIDEFILLER_DAEMON is not set");
        return;
    };
    let folder = tempfile::tempdir().unwrap();
    let name = format!("SlideFiller-test-{}", std::process::id());
    let mut command = daemon::command(Path::new(&program), Some(&name));
    // XDG_DATA_HOME also moves the lock file of the daemon out of the real user folder (Linux only).
    command
        .env("SLIDEFILLER_USER_PATH", folder.path())
        .env("XDG_DATA_HOME", folder.path());
    let started = Started {
        launcher: Arc::new(Mutex::new(Launcher::new(command))),
        stopping: Arc::new(AtomicBool::new(false)),
    };
    let (launcher, stopping) = (started.launcher.clone(), started.stopping.clone());
    let pipe = Pipe::new(pipe::address(&name, env::var_os("TMPDIR")), move || {
        if !stopping.load(Ordering::SeqCst) {
            launcher.lock().unwrap().start();
        }
    });
    let (sender, mut events) = unbounded_channel();
    pipe.open(move |message| {
        let _ = sender.send(message);
    })
    .await;

    assert_eq!(next(&mut events).await, PipeMessage::Opened);
    let listed = call(&pipe, &mut events, 1, "run.list").await;
    assert_eq!(listed["result"]["runs"], json!([]));

    let first = started.running().unwrap();
    kill(first);

    assert_eq!(next(&mut events).await, PipeMessage::Closed);
    assert_eq!(next(&mut events).await, PipeMessage::Opened);
    assert_ne!(started.running().unwrap(), first);
    let listed = call(&pipe, &mut events, 2, "run.list").await;
    assert_eq!(listed["result"]["runs"], json!([]));

    started.stopping.store(true, Ordering::SeqCst);
    // As at the end of the app, which is gone right after it.
    tokio::task::block_in_place(|| pipe.stop_daemon(PATIENCE));
    drop(pipe);
    timeout(PATIENCE, async {
        while started.running().is_some() {
            sleep(Duration::from_millis(50)).await;
        }
    })
    .await
    .unwrap();
}

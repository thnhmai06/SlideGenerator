//! Moves the daemon's messages without reading them: frames of a 4-byte big-endian length and UTF-8 JSON.

use std::{
    ffi::OsString,
    io,
    path::{Path, PathBuf},
    sync::{
        Arc, Mutex,
        atomic::{AtomicBool, Ordering},
    },
    thread,
    time::{Duration, Instant},
};

use serde::Serialize;
use sha2::{Digest, Sha256};
use tauri::{State, ipc::Channel};
use tokio::{
    io::{AsyncRead, AsyncReadExt, AsyncWrite, AsyncWriteExt},
    sync::mpsc::{UnboundedReceiver, UnboundedSender, unbounded_channel},
    task::JoinHandle,
    time::sleep,
};

use crate::peer;

/// What the page sends to end the daemon, for when the app ends without the page.
const SHUTDOWN: &str =
    r#"{"jsonrpc":"2.0","id":"exit","method":"send","params":["daemon.shutdown",{}]}"#;
const RETRY_DELAY: Duration = Duration::from_millis(300);
/// How long messages are collected after some were passed on. Each time costs the page a script of its own, and a run
/// sends thousands of messages a second.
const BATCH_DELAY: Duration = Duration::from_millis(16);

/// What the page hears of the connection.
#[derive(Clone, Debug, PartialEq, Serialize)]
#[serde(tag = "type", rename_all = "camelCase")]
pub enum PipeMessage {
    Opened,
    /// In the order they came.
    Received {
        messages: Vec<String>,
    },
    Closed,
}

/// The pipe's name: `overridden` when it has a value, else the one the daemon makes from the user's name.
pub fn name(overridden: Option<String>, user: &str) -> String {
    overridden
        .filter(|name| !name.is_empty())
        .unwrap_or_else(|| {
            let hash = Sha256::digest(user);
            let hex: String = hash[..8].iter().map(|byte| format!("{byte:02x}")).collect();
            format!("SlideFiller-{hex}")
        })
}

/// Where .NET puts the pipe of that name. `temp` is `TMPDIR`, which only Unix uses.
pub fn address(name: &str, temp: Option<OsString>) -> PathBuf {
    if cfg!(windows) {
        return format!(r"\\.\pipe\{name}").into();
    }
    let temp = temp
        .filter(|path| !path.is_empty())
        .unwrap_or_else(|| "/tmp".into());
    PathBuf::from(temp).join(format!("CoreFxPipe_{name}"))
}

/// The queue of the current connection, `None` without one.
type Queue = Arc<Mutex<Option<UnboundedSender<String>>>>;

/// A connection to the daemon that is made again whenever it is lost.
pub struct Pipe {
    address: PathBuf,
    launch: Arc<dyn Fn() + Send + Sync>,
    queue: Queue,
    released: Arc<AtomicBool>,
    task: tokio::sync::Mutex<Option<JoinHandle<()>>>,
}

impl Pipe {
    /// `launch` is called each time nothing answers at `address`.
    pub fn new(address: PathBuf, launch: impl Fn() + Send + Sync + 'static) -> Self {
        Self {
            address,
            launch: Arc::new(launch),
            queue: Queue::default(),
            released: Arc::default(),
            task: Default::default(),
        }
    }

    /// Starts connecting and tells `deliver` what happens. An earlier call is stopped first.
    pub async fn open(&self, deliver: impl Fn(PipeMessage) + Send + Sync + 'static) {
        let mut task = self.task.lock().await;
        if let Some(earlier) = task.take() {
            earlier.abort();
            // Returns once the task is gone, with its connection and its listener.
            let _ = earlier.await;
            replace(&self.queue, None);
        }
        self.released.store(false, Ordering::Relaxed);
        *task = Some(tokio::spawn(keep_connected(
            self.address.clone(),
            self.launch.clone(),
            self.queue.clone(),
            self.released.clone(),
            deliver,
        )));
    }

    /// Queues one message for the current connection. Without one it is dropped.
    pub fn write(&self, message: String) {
        if let Ok(queue) = self.queue.lock()
            && let Some(queue) = queue.as_ref()
        {
            // Fails only when the connection has just ended, and then dropping is right.
            let _ = queue.send(message);
        }
    }

    /// Keeps the current connection but neither connects nor starts a daemon after it, so that one that is told to stop
    /// stays stopped.
    pub fn release(&self) {
        self.released.store(true, Ordering::Relaxed);
    }

    /// Tells the daemon to stop, unless the page did when it released the pipe, and waits for at most `patience` until it
    /// has heard: it ends the connection then.
    pub fn stop_daemon(&self, patience: Duration) {
        if self.released.swap(true, Ordering::Relaxed) {
            return;
        }
        self.write(SHUTDOWN.into());
        let start = Instant::now();
        while start.elapsed() < patience && self.queue.lock().is_ok_and(|queue| queue.is_some()) {
            thread::sleep(Duration::from_millis(20));
        }
    }
}

fn replace(queue: &Queue, next: Option<UnboundedSender<String>>) {
    if let Ok(mut current) = queue.lock() {
        *current = next;
    }
}

async fn keep_connected(
    address: PathBuf,
    launch: Arc<dyn Fn() + Send + Sync>,
    queue: Queue,
    released: Arc<AtomicBool>,
    deliver: impl Fn(PipeMessage),
) {
    let mut refused = false;
    while !released.load(Ordering::Relaxed) {
        match connect(&address).await {
            Ok(connection) => {
                let (sender, queued) = unbounded_channel();
                replace(&queue, Some(sender));
                deliver(PipeMessage::Opened);
                let (reader, writer) = tokio::io::split(connection);
                // Both run at once: the daemon drops a client that stops reading, however long a write takes.
                tokio::select! {
                    () = receive(reader, &deliver) => {}
                    () = transmit(writer, queued) => {}
                }
                replace(&queue, None);
                deliver(PipeMessage::Closed);
            }
            // Another user holds the address, so a daemon of ours could not take it.
            Err(error) if error.kind() == io::ErrorKind::PermissionDenied => {
                if !refused {
                    refused = true;
                    eprintln!("the daemon's pipe is refused: {error}");
                }
            }
            Err(_) => launch(),
        }
        sleep(RETRY_DELAY).await;
    }
}

/// Connects, unless the pipe belongs to another user.
#[cfg(unix)]
pub async fn connect(address: &Path) -> io::Result<tokio::net::UnixStream> {
    let connection = tokio::net::UnixStream::connect(address).await?;
    peer::check(&connection)?;
    Ok(connection)
}

/// Connects, unless the pipe belongs to another user.
#[cfg(windows)]
pub async fn connect(
    address: &Path,
) -> io::Result<tokio::net::windows::named_pipe::NamedPipeClient> {
    let connection = tokio::net::windows::named_pipe::ClientOptions::new().open(address)?;
    peer::check(&connection)?;
    Ok(connection)
}

/// Passes frames on until the connection ends or a frame is broken: one after a rest at once, those that follow together.
async fn receive(reader: impl AsyncRead + Unpin, deliver: &impl Fn(PipeMessage)) {
    let (sender, mut arrived) = unbounded_channel();
    tokio::join!(read(reader, sender), async {
        while let Some(first) = arrived.recv().await {
            let mut messages = vec![first];
            while let Ok(next) = arrived.try_recv() {
                messages.push(next);
            }
            deliver(PipeMessage::Received { messages });
            sleep(BATCH_DELAY).await;
        }
    });
}

/// Reads frames until the connection ends or one is broken.
async fn read(mut reader: impl AsyncRead + Unpin, arrived: UnboundedSender<String>) {
    while let Ok(length) = reader.read_u32().await {
        // Grows with what arrives, so a broken length does not allocate gigabytes.
        let mut body = Vec::new();
        let read = (&mut reader)
            .take(length.into())
            .read_to_end(&mut body)
            .await;
        if read.is_err() || body.len() != length as usize {
            break;
        }
        let Ok(message) = String::from_utf8(body) else {
            break;
        };
        if arrived.send(message).is_err() {
            break;
        }
    }
}

/// Writes the queued messages until the connection ends.
async fn transmit(mut writer: impl AsyncWrite + Unpin, mut queued: UnboundedReceiver<String>) {
    while let Some(message) = queued.recv().await {
        let Ok(length) = u32::try_from(message.len()) else {
            break;
        };
        let sent = async {
            writer.write_u32(length).await?;
            writer.write_all(message.as_bytes()).await?;
            writer.flush().await
        };
        if sent.await.is_err() {
            break;
        }
    }
}

/// [`Pipe::open`] for the page.
#[tauri::command]
pub async fn pipe_open(pipe: State<'_, Pipe>, channel: Channel<PipeMessage>) -> Result<(), String> {
    pipe.open(move |message| {
        // Fails only when the page is gone, and the next page opens again.
        let _ = channel.send(message);
    })
    .await;
    Ok(())
}

/// [`Pipe::write`] for the page.
#[tauri::command]
pub fn pipe_write(pipe: State<'_, Pipe>, message: String) {
    pipe.write(message);
}

/// [`Pipe::release`] for the page.
#[tauri::command]
pub fn pipe_release(pipe: State<'_, Pipe>) {
    pipe.release();
}

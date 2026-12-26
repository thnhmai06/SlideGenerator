use std::{
    path::PathBuf,
    sync::{
        Arc, Mutex,
        atomic::{AtomicUsize, Ordering},
    },
    time::Duration,
};

use slidefiller_desktop_lib::{
    daemon::{self, Launcher},
    pipe::{self, Pipe, PipeMessage},
};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    sync::mpsc::{UnboundedReceiver, unbounded_channel},
    time::timeout,
};

const PATIENCE: Duration = Duration::from_secs(20);

#[cfg(unix)]
mod server {
    use std::path::{Path, PathBuf};
    use tokio::net::{UnixListener, UnixStream};

    pub type Connection = UnixStream;

    pub struct Server(UnixListener);

    pub fn address(folder: &Path) -> PathBuf {
        folder.join("pipe")
    }

    impl Server {
        pub fn bind(address: &Path) -> Self {
            Self(UnixListener::bind(address).unwrap())
        }

        pub async fn accept(&mut self) -> Connection {
            self.0.accept().await.unwrap().0
        }
    }
}

#[cfg(windows)]
mod server {
    use std::path::{Path, PathBuf};
    use tokio::net::windows::named_pipe::{NamedPipeServer, ServerOptions};

    pub type Connection = NamedPipeServer;

    pub struct Server(PathBuf, NamedPipeServer);

    pub fn address(folder: &Path) -> PathBuf {
        let unique = folder.file_name().unwrap().to_string_lossy();
        format!(r"\\.\pipe\slidefiller-test-{unique}").into()
    }

    impl Server {
        pub fn bind(address: &Path) -> Self {
            let first = ServerOptions::new().create(address).unwrap();
            Self(address.to_owned(), first)
        }

        pub async fn accept(&mut self) -> Connection {
            self.1.connect().await.unwrap();
            let next = ServerOptions::new().create(&self.0).unwrap();
            std::mem::replace(&mut self.1, next)
        }
    }
}

use server::{Connection, Server};

struct Fixture {
    _folder: tempfile::TempDir,
    address: PathBuf,
}

fn fixture() -> Fixture {
    let folder = tempfile::tempdir().unwrap();
    let address = server::address(folder.path());
    Fixture {
        _folder: folder,
        address,
    }
}

async fn open(pipe: &Pipe) -> UnboundedReceiver<PipeMessage> {
    let (sender, receiver) = unbounded_channel();
    pipe.open(move |message| {
        let _ = sender.send(message);
    })
    .await;
    receiver
}

async fn next(events: &mut UnboundedReceiver<PipeMessage>) -> PipeMessage {
    timeout(PATIENCE, events.recv()).await.unwrap().unwrap()
}

async fn accept(server: &mut Server) -> Connection {
    timeout(PATIENCE, server.accept()).await.unwrap()
}

async fn read_frame(connection: &mut Connection) -> String {
    let length = timeout(PATIENCE, connection.read_u32())
        .await
        .unwrap()
        .unwrap();
    let mut body = vec![0; length as usize];
    timeout(PATIENCE, connection.read_exact(&mut body))
        .await
        .unwrap()
        .unwrap();
    String::from_utf8(body).unwrap()
}

fn frame(message: &str) -> Vec<u8> {
    let mut bytes = (message.len() as u32).to_be_bytes().to_vec();
    bytes.extend_from_slice(message.as_bytes());
    bytes
}

fn received(message: &str) -> PipeMessage {
    PipeMessage::Received {
        messages: vec![message.into()],
    }
}

/// The next `count` messages, however they were put together, and in how many parts they came.
async fn next_messages(
    events: &mut UnboundedReceiver<PipeMessage>,
    count: usize,
) -> (Vec<String>, usize) {
    let (mut all, mut parts) = (Vec::new(), 0);
    while all.len() < count {
        match next(events).await {
            PipeMessage::Received { messages } => all.extend(messages),
            other => panic!("{other:?} came before the messages"),
        }
        parts += 1;
    }
    (all, parts)
}

#[test]
fn name_of_a_user_is_the_one_the_daemon_computes() {
    // printf %s nguyenvana | sha256sum | cut -c1-16
    assert_eq!(
        pipe::name(None, "nguyenvana"),
        "SlideFiller-a4c5535dc7803174"
    );
    assert_eq!(
        pipe::name(Some(String::new()), "Mai Thành"),
        "SlideFiller-76214804cefb78d6"
    );
}

#[test]
fn name_with_an_override_is_the_override() {
    assert_eq!(pipe::name(Some("other".into()), "nguyenvana"), "other");
}

#[cfg(unix)]
#[test]
fn address_on_unix_is_a_socket_in_the_temp_folder() {
    assert_eq!(
        pipe::address("n", Some("/var/t".into())),
        PathBuf::from("/var/t/CoreFxPipe_n")
    );
    for unset in [None, Some("".into())] {
        assert_eq!(
            pipe::address("n", unset),
            PathBuf::from("/tmp/CoreFxPipe_n")
        );
    }
}

#[cfg(windows)]
#[test]
fn address_on_windows_is_a_named_pipe() {
    assert_eq!(pipe::address("n", None), PathBuf::from(r"\\.\pipe\n"));
}

#[test]
fn message_to_the_page_is_tagged_with_its_type() {
    let json = |message| serde_json::to_string(&message).unwrap();

    assert_eq!(json(PipeMessage::Opened), r#"{"type":"opened"}"#);
    assert_eq!(json(PipeMessage::Closed), r#"{"type":"closed"}"#);
    assert_eq!(
        json(received("x")),
        r#"{"type":"received","messages":["x"]}"#
    );
}

#[tokio::test]
async fn write_on_a_connection_sends_frames_in_order() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    for message in ["Điểm học kỳ 😀", "", "third"] {
        pipe.write(message.into());
    }

    assert_eq!(read_frame(&mut connection).await, "Điểm học kỳ 😀");
    assert_eq!(read_frame(&mut connection).await, "");
    assert_eq!(read_frame(&mut connection).await, "third");
}

#[tokio::test]
async fn received_frames_split_into_single_bytes_are_put_together() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    for byte in frame("Lớp 10C") {
        connection.write_all(&[byte]).await.unwrap();
        tokio::task::yield_now().await;
    }

    assert_eq!(next(&mut events).await, received("Lớp 10C"));
}

#[tokio::test]
async fn received_frames_that_arrive_together_keep_their_order() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    let together = [frame("first"), frame(""), frame("third")].concat();
    connection.write_all(&together).await.unwrap();

    let (messages, _) = next_messages(&mut events, 3).await;
    assert_eq!(messages, ["first", "", "third"]);
}

#[tokio::test]
async fn received_burst_is_passed_on_in_few_parts() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    let sent: Vec<String> = (0..5000).map(|number| number.to_string()).collect();
    let burst: Vec<u8> = sent.iter().flat_map(|message| frame(message)).collect();
    connection.write_all(&burst).await.unwrap();

    let (messages, parts) = next_messages(&mut events, sent.len()).await;
    assert_eq!(messages, sent);
    assert!(parts < sent.len() / 10, "{parts} parts");
}

#[tokio::test]
async fn received_while_the_daemon_does_not_read_is_still_passed_on() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    // Far more than a socket buffers, so the write cannot finish.
    pipe.write("x".repeat(8 << 20));
    connection.write_all(&frame("event")).await.unwrap();

    assert_eq!(next(&mut events).await, received("event"));
}

#[tokio::test]
async fn closed_by_the_server_says_so_and_connects_again() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut events = open(&pipe).await;
    let connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    drop(connection);
    let _again = accept(&mut server).await;

    assert_eq!(next(&mut events).await, PipeMessage::Closed);
    assert_eq!(next(&mut events).await, PipeMessage::Opened);
}

#[tokio::test]
async fn write_without_a_connection_is_dropped_and_not_sent_later() {
    let fixture = fixture();
    let pipe = Pipe::new(fixture.address.clone(), || {});
    let mut events = open(&pipe).await;
    pipe.write("before the first connection".into());

    let mut server = Server::bind(&fixture.address);
    let connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);
    drop(connection);
    // The client has not seen the close yet: this is queued on the old connection.
    pipe.write("on the old connection".into());
    assert_eq!(next(&mut events).await, PipeMessage::Closed);
    pipe.write("between connections".into());

    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);
    pipe.write("after".into());

    assert_eq!(read_frame(&mut connection).await, "after");
}

#[tokio::test]
async fn open_called_again_closes_the_first_connection_and_silences_its_listener() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address, || {});
    let mut first = open(&pipe).await;
    let mut old = accept(&mut server).await;
    assert_eq!(next(&mut first).await, PipeMessage::Opened);

    let mut second = open(&pipe).await;

    assert_eq!(timeout(PATIENCE, first.recv()).await.unwrap(), None);
    let mut end = Vec::new();
    timeout(PATIENCE, old.read_to_end(&mut end))
        .await
        .unwrap()
        .unwrap();
    let mut new = accept(&mut server).await;
    assert_eq!(next(&mut second).await, PipeMessage::Opened);
    new.write_all(&frame("new")).await.unwrap();
    assert_eq!(next(&mut second).await, received("new"));
}

#[tokio::test]
async fn missing_daemon_program_does_not_end_the_loop() {
    let fixture = fixture();
    let missing = fixture.address.with_file_name("no-such-daemon");
    let launcher = Mutex::new(Launcher::new(daemon::command(&missing, None)));
    let attempts = Arc::new(AtomicUsize::new(0));
    let counted = attempts.clone();
    let pipe = Pipe::new(fixture.address.clone(), move || {
        launcher.lock().unwrap().start();
        counted.fetch_add(1, Ordering::SeqCst);
    });
    let mut events = open(&pipe).await;
    timeout(PATIENCE, async {
        while attempts.load(Ordering::SeqCst) < 3 {
            tokio::task::yield_now().await;
            tokio::time::sleep(Duration::from_millis(10)).await;
        }
    })
    .await
    .unwrap();

    let mut server = Server::bind(&fixture.address);
    let _connection = accept(&mut server).await;

    assert_eq!(next(&mut events).await, PipeMessage::Opened);
}

#[cfg(target_os = "linux")]
#[tokio::test]
async fn connect_to_the_pipe_of_another_user_is_refused() {
    let bus = std::path::Path::new("/run/dbus/system_bus_socket"); // served by root
    if !bus.exists() || rustix::process::geteuid().is_root() {
        return;
    }

    let error = pipe::connect(bus).await.unwrap_err();

    assert_eq!(error.kind(), std::io::ErrorKind::PermissionDenied);
}

#[tokio::test]
async fn a_released_pipe_keeps_its_connection_and_starts_no_daemon_after_it() {
    let fixture = fixture();
    let launches = Arc::new(AtomicUsize::new(0));
    let counter = launches.clone();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address.clone(), move || {
        counter.fetch_add(1, Ordering::Relaxed);
    });
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    pipe.release();
    pipe.write("stop".into());
    assert_eq!(read_frame(&mut connection).await, "stop");
    drop((connection, server));

    assert_eq!(next(&mut events).await, PipeMessage::Closed);
    // The task has ended and with it the sender.
    assert_eq!(timeout(PATIENCE, events.recv()).await.unwrap(), None);
    assert_eq!(launches.load(Ordering::Relaxed), 0);
}

#[tokio::test(flavor = "multi_thread")]
async fn stop_daemon_tells_it_and_waits_until_it_ends_the_connection() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Arc::new(Pipe::new(fixture.address.clone(), || {}));
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    let stopping = pipe.clone();
    let stopped = tokio::task::spawn_blocking(move || stopping.stop_daemon(PATIENCE));
    assert!(
        read_frame(&mut connection)
            .await
            .contains(r#""daemon.shutdown""#)
    );
    assert!(!stopped.is_finished());
    drop(connection);

    timeout(PATIENCE / 2, stopped).await.unwrap().unwrap();
}

#[tokio::test(flavor = "multi_thread")]
async fn stop_daemon_after_the_page_released_the_pipe_does_nothing() {
    let fixture = fixture();
    let mut server = Server::bind(&fixture.address);
    let pipe = Pipe::new(fixture.address.clone(), || {});
    let mut events = open(&pipe).await;
    let mut connection = accept(&mut server).await;
    assert_eq!(next(&mut events).await, PipeMessage::Opened);

    pipe.release();
    // Would wait for ever: the connection stays open.
    pipe.stop_daemon(Duration::MAX);
    pipe.write("next".into());

    assert_eq!(read_frame(&mut connection).await, "next");
}

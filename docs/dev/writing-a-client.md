# Make a presentation from your own program

In this tutorial you write a small Python client that asks the daemon to make a presentation and waits until it is done.
Everything the desktop app does goes through the same messages, so you can go on from here to any of it. The full contract
is in [PROTOCOL.md](../../daemon/PROTOCOL.md).

You need Python 3 on Linux or macOS. On Windows only the way to open the pipe differs: open
`\\.\pipe\SlideFiller-{hash}` as a file.

## 1. Start a daemon to play with

Give it a pipe and a data folder of its own. Then your runs do not mix with those of the app.

```bash
export SLIDEFILLER_USER_PATH=/tmp/slidefiller-play
cd daemon
dotnet run --project src/SlideFiller/SlideFiller.csproj -- serve --pipe play
```

It stops by itself after five minutes without a client.

## 2. Get the files

Take [`Staff.xlsx`](../site/static/samples/Staff.xlsx) and [`TeamCard.pptx`](../site/static/samples/TeamCard.pptx), the
samples of the user guide. The worksheet *Design* has four rows, and the slide has the placeholders `{{{Name}}}`, `{{{Role}}}`,
`{{{City}}}` and `{{{Email}}}` and a picture named *Photo*.

## 3. Write the client

Save this as `client.py`:

```python
import itertools, json, os, socket, sys

pipe = socket.socket(socket.AF_UNIX)
pipe.connect(os.path.join(os.environ.get("TMPDIR", "/tmp"), "CoreFxPipe_play"))
stream = pipe.makefile("rb")
ids = itertools.count(1)
events = []


def read():
    header = stream.read(4)
    if len(header) < 4:
        raise EOFError("the daemon closed the connection")
    return json.loads(stream.read(int.from_bytes(header, "big")))


def send(message, body):
    request = {"jsonrpc": "2.0", "id": next(ids), "method": "send", "params": [message, body]}
    data = json.dumps(request).encode()
    pipe.sendall(len(data).to_bytes(4, "big") + data)
    while True:
        answer = read()
        if "id" not in answer:
            events.append(answer["params"])  # an event may come before the answer
        elif "error" in answer:
            raise RuntimeError(answer["error"]["data"])
        else:
            return answer["result"]


workbook, template, folder = map(os.path.abspath, sys.argv[1:4])
middle = {"x": 0.5, "y": 0.5}
request = {
    "name": "Staff",
    "saveFolder": folder,
    "presentationType": "Pptx",
    "allowLocalPaths": False,
    "recipe": {
        "mappings": [
            {
                "sources": [{"workbook": {"path": workbook}, "worksheet": "Design"}],
                "template": {"path": template, "slide": 1},
                "texts": [
                    {"placeholders": [name], "columns": [name]}
                    for name in ("Name", "Role", "City", "Email")
                ],
                "images": [
                    {
                        "shapes": ["Photo"],
                        "columns": ["Photo"],
                        "crops": [
                            {"type": "Anchor", "anchorType": "Face", "anchorRatio": {"x": 0, "y": 0}, "pivot": middle},
                            {"type": "Interest", "interestType": "Entropy"},
                        ],
                    }
                ],
                "fillNotes": False,
            }
        ]
    },
}

# What would be made, and what is in the way?
check = send("generation.compile", request)
for worksheet in check["worksheets"]:
    print(worksheet["presentation"], worksheet["rows"], "rows")
    for finding in worksheet["problems"] + worksheet["warnings"]:
        print("  ", finding["type"], finding["message"])
if check["problems"] or any(worksheet["problems"] for worksheet in check["worksheets"]):
    sys.exit("not started")

run = send("generation.run", request)["run"]
while True:
    name, body = events.pop(0) if events else read()["params"]
    if name == "run.worksheet.changed" and body["run"] == run:
        print(body["worksheet"]["status"], body["worksheet"]["current"], "of", body["worksheet"]["total"])
    if name == "run.changed" and body["run"]["name"] == run:
        if body["run"]["status"] in ("Complete", "Failed", "Cancelled"):
            print("The run is", body["run"]["status"], "with", body["run"]["warnings"], "warnings")
            break
```

Run it:

```bash
python3 client.py Staff.xlsx TeamCard.pptx out
```

It prints the path of the presentation, the progress, and at last `The run is Complete with 0 warnings`. You find
`out/Staff/Design.pptx`.

Run it a second time and it stops with `Generation.NameTaken`: a run keeps its name until you delete it. It also warns that
the file is there already.

## What to take from it

**Compile first, but do not rely on it.** The files can change until the run starts, so `generation.run` checks again and can
refuse with `Generation.CompileFailed`.

**The answer to a command is not its result.** `generation.run` answers as soon as the run is in the queue. What happens next
comes as events, to every client.

**Read all the time.** An event can come before the answer you wait for. A client that falls 10,000 events behind is
disconnected.

**Show your own texts.** A problem has a `type` and data such as `path`. Write the sentence from those. `message` is for logs.

## Where to go on

| You want to | Read in PROTOCOL.md |
|---|---|
| Find and start the daemon of the user | [Connecting](../../daemon/PROTOCOL.md#connecting) |
| Show all runs and survive a lost connection | [Revision, connecting and losing the connection](../../daemon/PROTOCOL.md#revision-connecting-and-losing-the-connection) |
| Pause, resume, stop and reorder | [Commands on runs and worksheets](../../daemon/PROTOCOL.md#commands-on-runs-and-worksheets) |
| List worksheets, placeholders and picture shapes, and draw slides | [Reading documents for the form](../../daemon/PROTOCOL.md#reading-documents-for-the-form) |
| Tell what happened to each row | [Log files](../../daemon/PROTOCOL.md#log-files) |

In C# you do not need any of the plumbing: `DaemonClient` in `daemon/src/SlideFiller.Client` connects to the daemon or starts
it, and has a method for every request.

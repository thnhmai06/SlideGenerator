# Talking to the daemon

> This contract is being replaced. Until that work is done, this file describes the old one; the target is
> [`plans/desktop-ui.md`](plans/desktop-ui.md).

This document is for authors of a SlideFiller client in any language. A C# client can use `SlideFiller.Client`
(`DaemonClient`), which already does everything described here except the recovery after a lost connection.

The daemon is one background process per user. It owns the recipes, the workflows and the settings. Any number of clients
can connect at the same time, and every client receives every event. A client that disconnects never affects a running
workflow.

## Connecting

The daemon listens on a named pipe called `SlideFiller-{hash}`, where `{hash}` is the first 16 characters of the
lowercase hexadecimal SHA-256 of the operating system user name in UTF-8. The hash keeps different user names apart and
the socket path short.

| System | Address |
|---|---|
| Windows | `\\.\pipe\SlideFiller-{hash}` |
| Linux, macOS | Unix socket `CoreFxPipe_SlideFiller-{hash}` in the temp folder: `$TMPDIR` when set, else `/tmp` |

On Windows the pipe can be missing or busy for a moment while the daemon accepts another client, so a failed attempt is
worth repeating for a few seconds before you conclude that nothing listens.

Only the same user may connect. `SlideFiller serve --pipe <name>` makes the daemon listen on another name, which is useful
for tests. Set `SLIDEFILLER_USER_PATH` to another folder as well, or both daemons share one database.

If nothing listens, start `SlideFiller serve` detached and try again every few hundred milliseconds. A daemon that finds
another one running exits with code 0, so starting it twice is harmless. After `daemon.shutdown` the old process may
still be saving its work when the new one starts, and the new one then exits. A client that restarts the daemon must
therefore wait for the old process to exit, or start the daemon again while it retries.

The daemon stops by itself after 5 minutes with no client and no running workflow.

## Frames

Each message is a 4-byte big-endian length followed by that many bytes of UTF-8 JSON. The JSON is JSON-RPC 2.0 with
positional parameters.

A request calls the method `send` with the message name and its body. The body is an object, `{}` when the message has no
fields:

```json
{"jsonrpc":"2.0","id":1,"method":"send","params":["workflow.pause",{"id":{"value":"01a28523-57a1-79ed-9600-dce19da8e3c8"}}]}
```

The answer carries the same `id` and either `result` or `error`. Answers may arrive in another order than the requests.

An event is a notification without `id`. It can arrive at any moment, also between a request and its answer:

```json
{"jsonrpc":"2.0","method":"event","params":["workflow.statusChanged",{"id":{"value":"01a28523-57a1-79ed-9600-dce19da8e3c8"},"status":"Paused","timestamp":"2026-12-17T17:55:23.16+00:00"}]}
```

Field names are camelCase. Enum values are PascalCase strings. Timestamps are ISO 8601. Ignore events and fields you
do not know, so that a newer daemon keeps working with your client.

| Error code | Meaning |
|---|---|
| 1001 | Unknown message name |
| 1002 | The body does not fit the message |
| 1003 | The daemon failed while handling it; `message` says why, in at most 200 characters |

A broken frame ends the connection.

## Life of a client

1. Connect, and start reading at once.
2. Ask for the state with `workflow.list`, `recipe.list` and `settings.get`.
3. Apply events from then on. An event that arrived before the answer to `workflow.list` may already be part of it, so
   treat events as "the value is now X", never as "add one".
4. When the connection drops, connect again and repeat from step 2. Missed events are not sent again.

The daemon keeps up to 10 000 unread events for a client and disconnects it when there are more. Read without waiting
for the UI.

## Requests

`id` of a workflow is an object, `{"value":"<uuid>"}`. `job` is the index of the job in its workflow, from 0. A
*control result* is `Done`, `NotAllowed` or `NotFound`.

| Request | Body | Result |
|---|---|---|
| `workflow.list` | `filter`: `Active`, `Finished` or `All` | list of workflows |
| `workflow.get` | `id` | workflow, or `null` |
| `workflow.getLogs` | `id`, `after` | list of log entries, or `null` for an unknown id |
| `workflow.pause`, `.resume`, `.stop` | `id` | control result |
| `workflow.pauseAll`, `.stopAll` | | how many |
| `workflow.delete` | `id` | whether it existed |
| `workflow.deleteFinished` | | how many |
| `job.pause`, `.resume`, `.stop` | `id`, `job` | control result |
| `generation.preview` | `request` | list of planned jobs |
| `generation.start` | `request` | start result |
| `recipe.list` | | list of `{id, name, created, updated}` |
| `recipe.get` | `id` | recipe with its content, or `null` |
| `recipe.add` | `input` | `{id, name, created, updated}` |
| `recipe.update` | `id`, `input` | `{id, name, created, updated}` |
| `recipe.delete` | `id` | whether it existed |
| `recipe.export` | `id`, `path` | `{}` |
| `recipe.import` | `path` | `{id, name, created, updated}` |
| `document.summarizeWorkbook` | `workbook`: `{path, password?, separator?}` | sheets with row count, headers and first rows |
| `document.summarizePresentation` | `presentation`: `{path}` | slides with placeholders and image shapes |
| `document.getPreviews` | `presentation`, `slides`: `[{index}]` | list of `{slide, path, error}`; `path` is a PNG file |
| `settings.get` | | settings |
| `settings.update` | `setting`: the whole settings object | `{}` |
| `settings.reset` | | settings |
| `daemon.getLogs` | `after` | list of log entries |
| `daemon.shutdown` | | `{}`, see below |

Paths must be absolute: the daemon resolves a relative one against its own folder. Files never travel through the pipe.

A **workflow** is `{id, kind, name, status, created, finished, jobs}` and a **job** is
`{index, kind, status, phase, current, total, output, error}`. Both have a status of `Pending`, `Running`, `Paused`,
`Complete`, `Failed` or `Cancelled`; a job can also be `Skipped`. A failed or paused workflow can be resumed. `error`
is empty again after the daemon restarts; the log still has the reason.

### Generating

The `request` of `generation.preview` and `generation.start` is
`{recipeId, name, outputType, saveFolder, allowLocalPaths}`, with `outputType` `Pptx` or `Potx`.

A **planned job** is `{outputPath, workbook, worksheet, conflictKind, problem, hasBlockingConflict, isBlocked}`.
`conflictKind` is `None`, `OverwritesExistingFile` (a warning) or `ConflictsWithActiveRequest`. `problem` is `None`,
`WorkbookNotFound`, `TemplateNotFound`, `InvalidTemplateSlide`, `InvalidRowFilter`, `OverwritesInput` or
`UnsupportedOutputType`.

The **start result** names its case in `type`:

```json
{"type":"Started","workflowId":{"value":"01a28523-57a1-79ed-9600-dce19da8e3c8"}}
{"type":"Blocked","jobs":[{"outputPath":"/out/Data/Data.pptx","problem":"WorkbookNotFound","isBlocked":true}]}
```

(The planned job is shortened here.) `Blocked` starts nothing.

### Recipes

The `input` of `recipe.add` and `recipe.update` is `{name, recipe}`:

```json
{
  "name": "Certificates",
  "recipe": {
    "mappings": [{
      "sources": [{
        "workbook": {"path": "/in/people.xlsx"},
        "worksheet": {"name": "Sheet1"},
        "usedColumns": [{"name": "Name"}, {"name": "Photo"}],
        "rowFilter": {"mode": "IndexRange", "start": 2, "end": 5}
      }],
      "template": {"presentation": {"path": "/in/template.pptx"}, "slide": {"index": 1}},
      "texts": [{"placeholders": ["Name"], "columns": [{"name": "Name"}]}],
      "images": [{
        "shapes": [{"name": "Picture 3"}],
        "columns": [{"name": "Photo"}],
        "edit": {"roiOptions": [
          {"type": "Anchor", "anchorType": "Face", "anchorRatio": {"x": 0.5, "y": 0.4}, "pivot": {"x": 0.5, "y": 0.5}},
          {"type": "Interest", "interestType": "Attention"}
        ]},
        "fallbackImagePath": "/in/nobody.png"
      }]
    }]
  }
}
```

- `usedColumns`, `rowFilter` and `fallbackImagePath` are optional. Without the first two, all columns and rows are used.
- `rowFilter` is `{"mode":"All"}`, `{"mode":"IndexRange","start","end"}` or
  `{"mode":"PartitionBlock","partitionIndex","partitionCount"}`.
- `placeholders` hold the bare name. `"{{Name}}"` never matches, and the text comes out blank without an error.
- `anchorType` is `Image`, `Face`, `Eyes`, `Nose` or `Mouth`. `interestType` is `Entropy`, `Attention`, `Low`, `High` or
  `All`. The options are tried in order until one works.
- A workbook password is stored with the recipe, and an exported `.recipe` file contains it in plain text.

### Shutting down

`daemon.shutdown` disconnects every client. The daemon pauses the running workflows, saves and exits with code 0. The
pipe usually closes before the answer arrives, so a closed pipe means success. An updater must wait for the process to
exit before it replaces files. Paused workflows are still there at the next start, and none resumes by itself.

## Events

Every event also has a `timestamp`.

| Event | Body |
|---|---|
| `workflow.added` | `workflow` |
| `workflow.statusChanged` | `id`, `status` |
| `workflow.deleted` | `id` |
| `workflow.logWritten` | `id`, `entry` |
| `job.statusChanged` | `id`, `job`, `status`, `error` |
| `job.progressed` | `id`, `job`, `phase`, `current`, `total` (`null` until it is known) |
| `generation.rowProgressed` | `id`, `job`, `row`, `status`, `stage`, `note` |
| `recipe.changed` | `recipe`: `{id, name, created, updated}` |
| `recipe.deleted` | `id` |
| `settings.changed` | `setting` |
| `daemon.logWritten` | `entry` |

In `generation.rowProgressed`, `row` is the row number in the sheet, so the first data row is 2. `status` is `Waiting`,
`Processing`, `Done` or `Error`, and `stage` is `None`, `Downloading`, `CroppingImage` or `SavingOutput`. `note` tells why
an image is missing.

## Logs

A log entry is `{number, timestamp, level, job, row, message, error}`. `level` is `Debug`, `Information`, `Warning`,
`Error` or `Critical`. `job` and `row` are `null` when the entry belongs to the whole workflow or the whole job. `error`
is the detail of an exception, or `null`.

`number` starts at 1 and has no gaps. To show a log without holes or duplicates, keep the `logWritten` events you
receive, call `getLogs` with `after` set to the last number you have (0 for all), and drop every entry whose number you
already have. `daemon.getLogs` covers only the current run of the daemon, and its numbers start again with each run.

## Example

Python 3, no packages, on Linux and macOS. It prints the workflows, then every event.

```python
import getpass, hashlib, itertools, json, os, socket

user = hashlib.sha256(getpass.getuser().encode()).hexdigest()[:16]
pipe = socket.socket(socket.AF_UNIX)
pipe.connect(os.path.join(os.environ.get("TMPDIR", "/tmp"), f"CoreFxPipe_SlideFiller-{user}"))
stream = pipe.makefile("rb")
ids = itertools.count(1)


def read():
    header = stream.read(4)
    if len(header) < 4:
        raise EOFError("the daemon closed the connection")
    return json.loads(stream.read(int.from_bytes(header, "big")))


def show(message):
    name, body = message["params"]
    print(name, body)


def send(name, **body):
    request = {"jsonrpc": "2.0", "id": next(ids), "method": "send", "params": [name, body]}
    data = json.dumps(request).encode()
    pipe.sendall(len(data).to_bytes(4, "big") + data)
    while True:
        answer = read()
        if answer.get("id") != request["id"]:
            show(answer)
        elif "error" in answer:
            raise RuntimeError(answer["error"])
        else:
            return answer["result"]


for workflow in send("workflow.list", filter="All"):
    print(workflow["name"], workflow["status"])
while True:
    show(read())
```

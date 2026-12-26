# Messages and events

Inside the daemon every action is a Mediator message: requests are records implementing `IRequest<T>`, events derive from
`Event : INotification`. Messages live in `Messages/` of the owning Application module, handlers in `Handlers/` beside
them; each handler makes one call into an object or port. Objects publish through `IEventPublisher`, never through
`IPublisher`.

On the wire there are other types, defined in `SlideFiller.Protocol/Contract`. [PROTOCOL.md](../../daemon/PROTOCOL.md) describes all 25 requests and
14 events. Names are `module.action`, or `module.object.action` when a module has several objects, written by hand in
`MessageCatalog` and never derived from a type name.

`Server/` connects the two:

- **`Router`** and `Routes/` turn a wire request into a Mediator request and its answer back. Translation happens before
  the work starts, and an `ArgumentException` in it (a path that is not absolute, an extension that is not accepted) is
  `Protocol.InvalidBody`. Paths go through `Routes/Paths`.
- **`EventRelay`** turns internal events into wire events. An internal event it does not know stays inside.
- **`RunBoard`** keeps the tree run → workbook → worksheet that a client draws, built from the events. It gives every change its
  revision and sends it under one lock, so `run.list` holds exactly the changes up to the revision it names. A client
  that connects while worksheets run ends with the same tree as one that was there all the time. `Latest<T>` does the same for
  the settings and the update.
- **`WireModels`** gives log lines, settings and updates their wire form.

A new message needs: the wire record, one catalog line, a route or a relay, an example in `tests/fixtures/protocol`, and
its text in `PROTOCOL.md`. Tests fail when one of the first four is missing.

**Transport.** The pipe is `SlideFiller-{hash}` (the first 16 hex characters of the SHA-256 of the user name), opened with
`PipeOptions.CurrentUserOnly | Asynchronous`. StreamJsonRpc offers one method, `send(message, body)`, and one
notification, `event(type, body)`. A name is looked up in `MessageCatalog` and never resolved with `Type.GetType`. A body
is read strictly: a missing field, a `null` that is not allowed or an unknown field in `settings.update` is refused. A
client that falls 10,000 events behind is disconnected and reads again. A client that disconnects does not affect a run.

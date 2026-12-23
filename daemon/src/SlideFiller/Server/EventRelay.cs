/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: EventRelay.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using SlideFiller.Application.Generation.Messages;
using SlideFiller.Application.Settings.Messages;
using SlideFiller.Application.Updates.Messages;
using SlideFiller.Domain.Generation.Rows;
using SlideFiller.Protocol.Contract;
using Told = SlideFiller.Application.Workflows.Messages;
using Settings = SlideFiller.Protocol.Contract.Settings;
using SystemLine = SlideFiller.Application.Logging.Models.SystemLine;
using UpdateState = SlideFiller.Protocol.Contract.UpdateState;

namespace SlideFiller.Server;

/// <summary>Turns each event of the daemon into what the clients are told.</summary>
internal sealed class EventRelay
{
	private readonly Dictionary<Type, Action<Told.Event>> _relays = [];
	private readonly ClientSessions _sessions;

	public EventRelay(RunBoard board, Latest<Settings> settings, Latest<UpdateState> update, ClientSessions sessions)
	{
		_sessions = sessions;
		On<Told.WorkflowAdded>(board.Apply);
		On<Told.WorkflowChanged>(board.Apply);
		On<Told.WorkflowDeleted>(board.Apply);
		On<Told.WorkflowsReordered>(board.Apply);
		On<Told.JobChanged>(board.Apply);
		On<Told.JobDeleted>(board.Apply);
		On<Told.JobsReordered>(board.Apply);
		// Log lines and slide progress carry no revision and stay clear of the board's lock: logging must not wait for it.
		On<Told.WorkflowLogWritten>(e => sessions.Send("workflow.logWritten", new WorkflowLogWritten(
			e.Id.ToString(), WireModels.Line(e.Line, e.Id.ToString(), board.WorkbookOf), e.Timestamp)));
		On<RowProgressed>(e => sessions.Send("workflow.slide.progressed", new SlideProgressed(e.Id.ToString(),
			board.WorkbookOf(e.Job.ToString()) ?? "", e.Job.ToString(), e.Row,
			e.Status == RowStatus.Processing ? SlideStatus.Processing : SlideStatus.Done, e.Stage, e.Timestamp)));
		On<Application.Settings.Messages.SettingsChanged>(e =>
		{
			var next = WireModels.Of(e.Setting);
			settings.Set(next, revision => sessions.Send("settings.changed",
				new Protocol.Contract.SettingsChanged(revision, next, e.Timestamp)));
		});
		On<Application.Updates.Messages.UpdateChanged>(e =>
		{
			var next = WireModels.Of(e.Update);
			update.Set(next, revision => sessions.Send("update.changed",
				new Protocol.Contract.UpdateChanged(revision, next, e.Timestamp)));
		});
	}

	/// <summary>Checks whether clients hear of a type of event.</summary>
	public bool Relays(Type @event)
	{
		return _relays.ContainsKey(@event);
	}

	public void Relay(Told.Event @event)
	{
		if (_relays.TryGetValue(@event.GetType(), out var relay)) relay(@event);
	}

	/// <summary>Tells a line of the daemon's own log, once it is in the file.</summary>
	public void Announce(SystemLine line)
	{
		_sessions.Send("daemon.logWritten", new DaemonLogWritten(WireModels.Line(line), line.Timestamp));
	}

	private void On<T>(Action<T> relay) where T : Told.Event
	{
		_relays.Add(typeof(T), @event => relay((T)@event));
	}
}

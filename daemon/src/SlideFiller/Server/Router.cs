/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller
 * File: Router.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

namespace SlideFiller.Server;

/// <summary>What the daemon does for each request of the contract.</summary>
/// <remarks>
///     A route first translates the request, where a value that cannot be taken is the client's mistake, and gives back
///     the work, where a failure is the daemon's.
/// </remarks>
internal sealed class Router
{
	private readonly Dictionary<string, Func<object, Func<Task<object>>>> _routes = [];

	/// <summary>The names that have a route.</summary>
	public IReadOnlyCollection<string> Names => _routes.Keys;

	/// <summary>Adds a request that has to be translated.</summary>
	public void On<TRequest, TReply>(string name, Func<TRequest, Func<Task<TReply>>> translate) where TReply : notnull
	{
		_routes.Add(name, request =>
		{
			var work = translate((TRequest)request);
			return async () => await work().ConfigureAwait(false);
		});
	}

	/// <summary>Adds a request whose work takes it as it is.</summary>
	public void Do<TRequest, TReply>(string name, Func<TRequest, Task<TReply>> work) where TReply : notnull
	{
		On<TRequest, TReply>(name, request => () => work(request));
	}

	/// <summary>Translates a request into its work.</summary>
	/// <exception cref="ArgumentException">A value of the request is not acceptable.</exception>
	public Func<Task<object>> Translate(string name, object request)
	{
		return _routes[name](request);
	}
}

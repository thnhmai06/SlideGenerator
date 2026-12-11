/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Architecture.Tests
 * File: AsyncRuleTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Xunit;

namespace SlideGenerator.Architecture.Tests;

/// <summary>
///     Domain models are pure: they declare no asynchronous member and hold no <see cref="Lock" />; the live objects
///     that wait and synchronize belong to Application.
/// </summary>
public sealed class AsyncRuleTests
{
	private const BindingFlags Declared =
		BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static |
		BindingFlags.DeclaredOnly;

	private static readonly Assembly[] DomainAssemblies = LoadDomainAssemblies();

	/// <summary>No Domain type exposes a member that returns a task, or holds a lock field.</summary>
	[Fact]
	public void Domain_DeclaresNoTaskMembersAndNoLocks()
	{
		var found = DomainAssemblies.SelectMany(TaskMembers).Concat(DomainAssemblies.SelectMany(LockFields));

		found.Should().BeEmpty();
	}

	/// <summary>The scan sees the Domain assemblies, so an empty result means there is nothing to find.</summary>
	[Fact]
	public void Scan_FindsTheDomainWorkflowsAssembly()
	{
		DomainAssemblies.Select(a => a.GetName().Name).Should().Contain("SlideGenerator.Domain.Workflows");
	}

	/// <summary>Positive control: the same scan finds task-returning members in Application.Workflows.</summary>
	[Fact]
	public void Scan_FindsTaskMembersInApplicationWorkflows()
	{
		var application = Assembly.Load("SlideGenerator.Application.Workflows");

		TaskMembers(application).Should().NotBeEmpty();
	}

	private static Assembly[] LoadDomainAssemblies()
	{
		return Directory.GetFiles(AppContext.BaseDirectory, "SlideGenerator.Domain.*.dll")
			.Where(file => !file.EndsWith(".Tests.dll"))
			.Select(Assembly.LoadFrom)
			.ToArray();
	}

	private static IEnumerable<string> TaskMembers(Assembly assembly)
	{
		foreach (var type in Types(assembly))
		{
			foreach (var method in type.GetMethods(Declared).Where(IsReachable))
				if (IsTask(method.ReturnType))
					yield return $"{type.FullName}.{method.Name}";

			foreach (var property in type.GetProperties(Declared))
				if (IsTask(property.PropertyType) &&
				    ((property.GetMethod is { } get && IsReachable(get)) ||
				     (property.SetMethod is { } set && IsReachable(set))))
					yield return $"{type.FullName}.{property.Name}";
		}
	}

	private static IEnumerable<string> LockFields(Assembly assembly)
	{
		return Types(assembly).SelectMany(type => type.GetFields(Declared)
			.Where(field => field.FieldType == typeof(Lock)).Select(field => $"{type.FullName}.{field.Name}"));
	}

	private static IEnumerable<Type> Types(Assembly assembly)
	{
		return assembly.GetTypes().Where(type => type.GetCustomAttribute<CompilerGeneratedAttribute>() is null);
	}

	/// <summary>Public, protected or internal; private members are not part of the model's surface.</summary>
	private static bool IsReachable(MethodBase method)
	{
		return !method.IsPrivate;
	}

	private static bool IsTask(Type type)
	{
		return typeof(Task).IsAssignableFrom(type) || type == typeof(ValueTask) ||
		       (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>));
	}
}
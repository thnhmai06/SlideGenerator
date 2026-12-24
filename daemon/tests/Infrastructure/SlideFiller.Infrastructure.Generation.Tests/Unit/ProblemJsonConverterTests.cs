/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideFiller
 * Project: SlideFiller.Infrastructure.Generation.Tests
 * File: ProblemJsonConverterTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Text.Json;
using FluentAssertions;
using SlideFiller.Domain.Documents.Workbooks;
using SlideFiller.Domain.Generation.Jobs;
using SlideFiller.Domain.Generation.Pictures;
using SlideFiller.Infrastructure.Generation.Serialization;
using SlideFiller.Shared;
using Xunit;

namespace SlideFiller.Infrastructure.Generation.Tests.Unit;

/// <summary>Problems survive being stored, under names that are listed by hand.</summary>
public sealed class ProblemJsonConverterTests
{
	private static readonly JsonSerializerOptions Options = new() { Converters = { new ProblemJsonConverter() } };

	private static IEnumerable<Type> Concrete => new[]
		{
			typeof(Problem).Assembly, typeof(WorkbookProblem).Assembly, typeof(PictureProblem).Assembly
		}
		.SelectMany(assembly => assembly.GetTypes())
		.Where(type => !type.IsAbstract && type.IsSubclassOf(typeof(Problem)));

	/// <summary>No concrete problem of documents, generation or the shared kernel is left without a name.</summary>
	[Fact]
	public void Types_EveryConcreteProblem_IsListed()
	{
		ProblemJsonConverter.Types.Values.Should().BeEquivalentTo(Concrete);
	}

	/// <summary>Every listed problem comes back as it was.</summary>
	[Fact]
	public void Write_ThenRead_GivesTheSameProblem()
	{
		foreach (var (name, type) in ProblemJsonConverter.Types)
		{
			var constructor = type.GetConstructors().Single();
			var problem = (Problem)constructor.Invoke([
				.. constructor.GetParameters().Select(p => p.ParameterType == typeof(string) ? "x" :
					p.ParameterType == typeof(IReadOnlyList<Problem>) ? new Problem[] { new UnexpectedProblem("w") } :
					p.ParameterType == typeof(IReadOnlyList<CompiledWorksheet>) ? new CompiledWorksheet[]
						{ new("w", "s", "o", 1, [new UnexpectedProblem("p")], []) } : (object)7)
			]);

			var json = JsonSerializer.Serialize(problem, Options);

			JsonDocument.Parse(json).RootElement.GetProperty("type").GetString().Should().Be(name);
			JsonSerializer.Deserialize<Problem>(json, Options).Should().BeOfType(type).And
				.BeEquivalentTo<object>(problem, options => options.PreferringRuntimeMemberTypes());
		}
	}

	/// <summary>A name written by another version reads as an unexpected problem with its sentence.</summary>
	[Fact]
	public void Read_UnknownName_IsUnexpected()
	{
		JsonSerializer.Deserialize<Problem>("""{"type":"Gone.Away","Message":"was there"}""", Options).Should()
			.Be(new UnexpectedProblem("was there"));
		JsonSerializer.Deserialize<Problem>("""{"type":"Gone.Away"}""", Options).Should()
			.Be(new UnexpectedProblem("Gone.Away"));
	}

	/// <summary>
	///     A problem that is not listed is stored by its sentence: a job that ends must never fail because of its reason.
	/// </summary>
	[Fact]
	public void Write_UnlistedProblem_KeepsItsSentence()
	{
		var json = JsonSerializer.Serialize<Problem>(new Unlisted(), Options);

		JsonSerializer.Deserialize<Problem>(json, Options).Should().Be(new UnexpectedProblem("not in the table"));
	}

	private sealed record Unlisted : Problem
	{
		public override string Message => "not in the table";
	}
}

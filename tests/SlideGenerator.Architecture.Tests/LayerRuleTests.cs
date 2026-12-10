/*
 * Copyright (C) 2026 Thành Mai (thnhmai06)
 *
 * Solution: SlideGenerator
 * Project: SlideGenerator.Architecture.Tests
 * File: LayerRuleTests.cs
 *
 * This file is part of this solution.
 * You can find the full source code here: https://github.com/thnhmai06/SlideGenerator.
 *
 * Licensed under the Apache License 2.0.
 * See the LICENSE file in the project root for full license information.
 */

using System.Xml.Linq;
using FluentAssertions;
using Xunit;

namespace SlideGenerator.Architecture.Tests;

/// <summary>
///     Clean Architecture dependency rules, checked on the project files: Domain depends on nothing but Domain and
///     Shared; Application on Domain, Application and Shared; Infrastructure never on Host.
/// </summary>
public sealed class LayerRuleTests
{
	private static readonly string[] OuterPackages =
	[
		"Serilog", "Syncfusion", "NetVips", "OpenCvSharp", "Microsoft.Data.Sqlite", "Dapper", "dbup",
		"Avalonia", "Microsoft.EntityFrameworkCore", "System.Text.Json"
	];

	private static readonly Project[] Projects = LoadProjects();

	/// <summary>
	///     Allowed Application-to-Application references per module (Domain and Shared are always allowed).
	///     Modules depend on one another only along these edges.
	/// </summary>
	private static readonly Dictionary<string, string[]> ApplicationEdges = new()
	{
		["Cloud"] = [],
		["Documents"] = [],
		["Images"] = [],
		["Imaging"] = ["Images"],
		["Logging"] = [],
		["Settings"] = [],
		["Storage"] = [],
		["Workflows"] = ["Logging", "Storage"],
		["Recipes"] = ["Cloud", "Documents", "Images", "Imaging", "Logging", "Settings", "Storage", "Workflows"]
	};

	/// <summary>Domain projects reference only Domain projects and the shared kernel.</summary>
	[Fact]
	public void Domain_ReferencesOnlyDomainAndShared()
	{
		Violations("Domain", r => !r.StartsWith("SlideGenerator.Domain.") && r != "SlideGenerator.Shared")
			.Should().BeEmpty();
	}

	/// <summary>Application projects never reference Infrastructure or Host projects.</summary>
	[Fact]
	public void Application_ReferencesOnlyInnerLayers()
	{
		Violations("Application",
				r => !r.StartsWith("SlideGenerator.Domain.") && !r.StartsWith("SlideGenerator.Application.")
				                                             && r != "SlideGenerator.Shared")
			.Should().BeEmpty();
	}

	/// <summary>Infrastructure projects never reference the Host.</summary>
	[Fact]
	public void Infrastructure_DoesNotReferenceHost()
	{
		Violations("Infrastructure", r => r.StartsWith("SlideGenerator.Host.")).Should().BeEmpty();
	}

	/// <summary>Application modules reference only the modules the module map allows.</summary>
	[Fact]
	public void ApplicationModules_FollowTheModuleMap()
	{
		var found = Projects.Where(p => p.Layer == "Application").SelectMany(p =>
		{
			var module = p.Name["SlideGenerator.Application.".Length..];
			var allowed = ApplicationEdges.TryGetValue(module, out var a) ? a : [];
			return p.References.Where(r => r.StartsWith("SlideGenerator.Application.")
			                               && r != "SlideGenerator.Application.Storage"
			                               && !allowed.Contains(r["SlideGenerator.Application.".Length..]))
				.Select(r => $"{p.Name} -> {r}");
		});
		found.Should().BeEmpty();
	}

	/// <summary>An Infrastructure module never references another module's Infrastructure, except the shared helpers.</summary>
	[Fact]
	public void InfrastructureModules_DoNotReferenceEachOther()
	{
		string[] shared = ["Persistence", "Shared"];
		var found = Projects.Where(p => p.Layer == "Infrastructure").SelectMany(p =>
			p.References.Where(r => r.StartsWith("SlideGenerator.Infrastructure.")
			                        && !shared.Contains(r["SlideGenerator.Infrastructure.".Length..]))
				.Select(r => $"{p.Name} -> {r}"));
		found.Should().BeEmpty();
	}

	/// <summary>Domain and Application stay free of framework and I/O packages.</summary>
	[Theory]
	[InlineData("Domain")]
	[InlineData("Application")]
	public void InnerLayers_HaveNoOuterPackages(string layer)
	{
		var found = Projects.Where(p => p.Layer == layer)
			.SelectMany(p => p.Packages.Where(pkg => OuterPackages.Any(o =>
				pkg.StartsWith(o, StringComparison.OrdinalIgnoreCase))).Select(pkg => $"{p.Name} -> {pkg}"));
		found.Should().BeEmpty();
	}

	private static IEnumerable<string> Violations(string layer, Func<string, bool> forbidden)
	{
		return Projects.Where(p => p.Layer == layer)
			.SelectMany(p => p.References.Where(forbidden).Select(r => $"{p.Name} -> {r}"));
	}

	private static Project[] LoadProjects()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !dir.GetFiles("SlideGenerator.slnx").Any())
			dir = dir.Parent;
		var root = dir?.FullName ?? throw new InvalidOperationException("SlideGenerator.slnx not found");

		return Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories)
			.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
			.Select(f =>
			{
				var xml = XDocument.Load(f);
				var name = Path.GetFileNameWithoutExtension(f);
				var layer = name.Split('.').ElementAtOrDefault(1) ?? "";
				return new Project(name, layer,
					xml.Descendants("ProjectReference")
						.Select(e =>
							Path.GetFileNameWithoutExtension(
								((string?)e.Attribute("Include") ?? "").Replace('\\', '/'))).ToArray(),
					xml.Descendants("PackageReference").Select(e => (string?)e.Attribute("Include") ?? "").ToArray());
			}).ToArray();
	}

	private sealed record Project(string Name, string Layer, string[] References, string[] Packages);
}
# ADR-271: Ariadne.NET's Native AOT scope and remaining exceptions

## Status

accepted (2026-12-15)

## Context

Product-line ADR-221 rules out runtime reflection and assembly scanning, and ADR-222 asks libraries to be Native AOT compatible and applications and CLIs to ship as Native AOT, or to say in a product ADR why not yet. A conformance check on 2026-12-13 ([#200](https://github.com/MarcelRoozekrans/Ariadne.NET/issues/200)) found that only `Ariadne.NET.Abstractions` was marked `IsAotCompatible` and proven by the `aot-smoke` job. It also found three things that do not meet the rules:

1. Both MCP hosts registered their tools and resources with `WithToolsFromAssembly()` and `WithResourcesFromAssembly()`, which scan the assembly at run time.
2. The engine read `imports.yaml` with YamlDotNet's reflection-based deserializer, which fails in a Native AOT app, and `.git-info.json` with reflection-based JSON.
3. Every host (the `ariadne` CLI with its `hook` command and both MCP hosts) and the `Ariadne.NET.Testing` package load solutions through `Ariadne.NET.Workspaces`, which uses `MSBuildWorkspace`. `MSBuildWorkspace` locates an installed MSBuild with `Microsoft.Build.Locator` and starts BuildHost processes at run time. A Native AOT app cannot do either.

A Native AOT probe on 2026-12-15 (a linux-x64 console app over the engine) ran pack loading, `builtin://` resolution, `imports.yaml` loading and validation of a Roslyn `CSharpCompilation` with the expected result. Before the `imports.yaml` change the imports load failed under AOT. The only ILC warning left was IL2104: "Assembly 'Microsoft.CodeAnalysis' produced trim warnings". That warning comes from Roslyn itself.

## Decision

* The MCP hosts register each tool and resource type through the SDK's generic `WithTools<T>()` and `WithResources<T>()`, in one shared `WithAriadneToolsAndResources()` that the stdio host, the HTTP host and the test harness all call. A test checks that the server lists every attributed tool and resource, so a tool class missing from it fails that test.
* The engine reads `imports.yaml` by walking YamlDotNet's representation model, as `PackYamlReader` does for rule packs, and `.git-info.json` through a source-generated `JsonSerializerContext`. A key given twice in one `imports.yaml` mapping is now a schema mismatch instead of last-wins.
* `Ariadne.NET`, `Ariadne.NET.Mcp` and `Ariadne.NET.Mcp.Http` set `IsAotCompatible`, so the trim and AOT analyzers run on them with warnings as errors.
* The engine is not added to the `aot-smoke` job yet. That job publishes with `-warnaserror`, and Roslyn's IL2104 would fail it. It is added once `Microsoft.CodeAnalysis` publishes trim-clean, or once ILC can scope the warning to that one assembly without hiding warnings from Ariadne's own code.
* `Ariadne.NET.Workspaces` and `Ariadne.NET.Testing` build clean with `IsAotCompatible`, but are not marked: marking them would claim that `MSBuildWorkspace` works under Native AOT, and it does not.
* The CLI, the hooks and both MCP hosts stay framework-dependent, as an exception to ADR-222. They need `MSBuildWorkspace` to load the solution they validate.
* Native AOT stays the goal for the hosts. It needs a solution loader without MSBuild, for example one that reads project files and builds the `Compilation` itself, or one that takes a compilation from a build the user already ran. That is its own piece of work, planned when the hosts' start-up time or size becomes a problem.

## Consequences

* A new MCP tool or resource class has to be added to `WithAriadneToolsAndResources()`; the registration test fails until it is.
* A host or package that loads solutions inherits the MSBuild exception. Code that only needs the engine can be published as Native AOT today and gets Roslyn's IL2104 warning.
* A new package that does not load solutions must build with `IsAotCompatible`, unless this ADR is amended to list it.

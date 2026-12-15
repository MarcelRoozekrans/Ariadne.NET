using System.Reflection;
using Ariadne.NET.Mcp.Tools;
using FluentAssertions;
using ModelContextProtocol.Server;

namespace Ariadne.NET.Mcp.Tests;

/// <summary>
/// The hosts register the tool and resource types by name instead of scanning the assembly, so a new type that is
/// not added to <c>WithAriadneToolsAndResources</c> would silently be missing from the server.
/// </summary>
public class McpRegistrationTests
{
    private static readonly Type[] McpTypes = typeof(RuleTools).Assembly.GetTypes();

    [Fact]
    public async Task Server_ListsEveryToolInTheAssembly()
    {
        var expected = McpTypes
            .Where(type => type.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Select(method => method.GetCustomAttribute<McpServerToolAttribute>())
            .OfType<McpServerToolAttribute>()
            .Select(attribute => attribute.Name)
            .ToList();

        await using var harness = await McpClientHarness.StartAsync();
        var tools = await harness.Client.ListToolsAsync();

        expected.Should().NotBeEmpty().And.OnlyContain(name => name != null);
        tools.Select(tool => tool.Name).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Server_ListsEveryResourceTemplateInTheAssembly()
    {
        var expected = McpTypes
            .Where(type => type.GetCustomAttribute<McpServerResourceTypeAttribute>() is not null)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
            .Select(method => method.GetCustomAttribute<McpServerResourceAttribute>())
            .OfType<McpServerResourceAttribute>()
            .Select(attribute => attribute.UriTemplate)
            .ToList();

        await using var harness = await McpClientHarness.StartAsync();
        var templates = await harness.Client.ListResourceTemplatesAsync();

        expected.Should().NotBeEmpty().And.OnlyContain(uri => uri != null);
        templates.Select(template => template.UriTemplate).Should().BeEquivalentTo(expected);
    }
}

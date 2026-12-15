using Ariadne.NET.Mcp.Resources;
using Ariadne.NET.Mcp.Tools;
using ModelContextProtocol.Server;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds the Ariadne MCP tools and resources to an MCP server.</summary>
public static class AriadneMcpServerBuilderExtensions
{
    /// <summary>
    /// Registers every Ariadne tool and resource type by name, so the server reads their members through the SDK's
    /// generic, trim-safe overloads instead of scanning an assembly at run time. A new tool or resource type is added
    /// here; <c>McpRegistrationTests</c> fails when one is missing.
    /// </summary>
    /// <param name="builder">The MCP server builder.</param>
    /// <returns>The same builder.</returns>
    public static IMcpServerBuilder WithAriadneToolsAndResources(this IMcpServerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .WithTools<GenerateTools>()
            .WithTools<RuleTools>()
            .WithTools<TemplateTools>()
            .WithTools<ValidationTools>()
            .WithResources<PackResources>();
    }
}

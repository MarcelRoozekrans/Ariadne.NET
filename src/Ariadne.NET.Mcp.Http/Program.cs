var builder = WebApplication.CreateBuilder(args);

builder.Services.AddAriadneNETServices();
builder.Services.AddAriadneNETWorkspaces();
builder.Services.AddAriadneNETMcpServices();
builder.Services
    .AddMcpServer()
    .WithHttpTransport()
    .WithAriadneToolsAndResources();

var app = builder.Build();

app.MapMcp();

app.Run();

namespace Ariadne.NET.Mcp.Http
{
    public partial class Program;
}

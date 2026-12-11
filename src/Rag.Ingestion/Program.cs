using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rag.Ingestion;

// Usage (from src/Rag.Ingestion, or with dotnet run --project):
//   dotnet run -- --provider Ollama
//   dotnet run -- --provider AzureFoundry --docs ../../samples/docs
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Configuration.AddCommandLine(args, new Dictionary<string, string>
{
    ["--provider"] = "AI:Provider",
    ["--docs"] = "Ingestion:DocsPath",
});

builder.Services.AddOptions<IngestionOptions>().Bind(builder.Configuration.GetSection(IngestionOptions.SectionName));
builder.Services.AddRagCore(builder.Configuration);
builder.Services.AddRagProvider(builder.Configuration);
builder.Services.AddSingleton<IngestionPipeline>();

using var host = builder.Build();
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

try
{
    var count = await host.Services.GetRequiredService<IngestionPipeline>().RunAsync(cts.Token);
    return count > 0 ? 0 : 1;
}
catch (HttpRequestException ex)
{
    await Console.Error.WriteLineAsync($"Could not reach the model endpoint ({ex.Message}). Is Ollama running, or are the Azure endpoints and RBAC roles set?");
    return 2;
}

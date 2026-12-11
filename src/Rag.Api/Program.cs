using System.Security.Claims;
using System.Threading.RateLimiting;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Rag.Api.Endpoints;
using Rag.Core.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRagCore(builder.Configuration);
builder.Services.AddRagProvider(builder.Configuration);
builder.Services.AddRagAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddProblemDetails();

// Per-user fixed window: model calls are the expensive part, so each caller gets a small budget.
var permitsPerMinute = builder.Configuration.GetValue("RateLimiting:AskPermitsPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AskEndpoint.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("oid")
                ?? context.Connection.RemoteIpAddress?.ToString()
                ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

// Traces: HTTP request → rag.ask → rag.retrieve / rag.embed → rag.generate (+ gen_ai spans from Microsoft.Extensions.AI).
// Exported over OTLP when OTEL_EXPORTER_OTLP_ENDPOINT is set (e.g. Aspire dashboard, Jaeger, Azure Monitor collector).
var otel = builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("rag-api"))
    .WithTracing(tracing => tracing
        .AddAspNetCoreInstrumentation()
        .AddSource(RagTelemetry.SourceName))
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()
        .AddMeter(RagTelemetry.SourceName));

if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    otel.UseOtlpExporter();
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAskEndpoint();

app.Run();

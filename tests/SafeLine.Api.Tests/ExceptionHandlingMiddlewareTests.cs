using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SafeLine.Api.Middlewares;

namespace SafeLine.Api.Tests;

public sealed class ExceptionHandlingMiddlewareTests
{
    [Fact]
    public async Task LogsExceptionAndTraceIdWithoutRequestPathAndReturnsGenericError()
    {
        const string traceId = "trace-id-for-test";
        const string requestPath = "/api/cases/private-case-id/messages";
        var exception = new InvalidOperationException("Sensitive Firestore detail.");
        var logger = new CapturingLogger();
        var middleware = new ExceptionHandlingMiddleware(
            _ => Task.FromException(exception),
            logger);
        var context = new DefaultHttpContext();
        context.TraceIdentifier = traceId;
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = requestPath;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("Erro interno do servidor.", response.RootElement.GetProperty("title").GetString());
        Assert.Equal("Não foi possível concluir a operação.", response.RootElement.GetProperty("detail").GetString());
        Assert.Equal(traceId, response.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain(exception.Message, await ReadResponseAsync(context.Response.Body));

        var logEntry = Assert.Single(logger.Entries);
        Assert.Same(exception, logEntry.Exception);
        Assert.Contains(traceId, logEntry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(requestPath, logEntry.Message, StringComparison.Ordinal);
    }

    private static async Task<string> ReadResponseAsync(Stream stream)
    {
        stream.Position = 0;
        using var reader = new StreamReader(stream, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }

    private sealed class CapturingLogger : ILogger<ExceptionHandlingMiddleware>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(new LogEntry(formatter(state, exception), exception));
        }
    }

    private sealed record LogEntry(string Message, Exception? Exception);
}

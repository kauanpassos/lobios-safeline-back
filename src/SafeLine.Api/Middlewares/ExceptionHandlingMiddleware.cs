using Microsoft.AspNetCore.Mvc;

namespace SafeLine.Api.Middlewares;

public sealed class ExceptionHandlingMiddleware
{
	private readonly RequestDelegate _next;
	private readonly ILogger<ExceptionHandlingMiddleware> _logger;

	public ExceptionHandlingMiddleware(
		RequestDelegate next,
		ILogger<ExceptionHandlingMiddleware> logger)
	{
		_next = next;
		_logger = logger;
	}

	public async Task InvokeAsync(HttpContext context)
	{
		try
		{
			await _next(context);
		}
		catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
		{
			if (!context.Response.HasStarted)
			{
				context.Response.StatusCode = 499;
			}
		}
		catch (Exception exception)
		{
			_logger.LogError(
				exception,
				"Unhandled exception while processing {Method} {Path}. TraceId: {TraceId}",
				context.Request.Method,
				context.Request.Path,
				context.TraceIdentifier);

			if (context.Response.HasStarted)
			{
				throw;
			}

			context.Response.Clear();
			context.Response.StatusCode = StatusCodes.Status500InternalServerError;
			context.Response.ContentType = "application/problem+json";

			var problem = new ProblemDetails
			{
				Status = StatusCodes.Status500InternalServerError,
				Title = "Erro interno do servidor.",
				Detail = "Não foi possível concluir a operação.",
				Instance = context.Request.Path
			};
			problem.Extensions["traceId"] = context.TraceIdentifier;

			await context.Response.WriteAsJsonAsync(problem, cancellationToken: CancellationToken.None);
		}
	}
}

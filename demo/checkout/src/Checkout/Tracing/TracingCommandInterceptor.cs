using System.Data.Common;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Checkout.Tracing;

/// <summary>
/// For every SQL statement: starts one DB CLIENT span, puts its trace_id and span_id in a SQL comment
/// at the start of the statement, and ends the span when the statement's results are read.
/// The span is created here, not by the Npgsql instrumentation, because Npgsql starts its own span only
/// after this interceptor runs, so the comment could not carry that span's id (decisions.md D-012, V13).
/// </summary>
public sealed class TracingCommandInterceptor : DbCommandInterceptor
{
    private readonly ConditionalWeakTable<DbCommand, Activity> _spans = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        StartSpan(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        StartSpan(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        StartSpan(command);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        StartSpan(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        StartSpan(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        StartSpan(command);
        return ValueTask.FromResult(result);
    }

    // A reader's span ends when the reader is disposed, so it covers reading all rows.
    public override InterceptionResult DataReaderDisposing(
        DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
    {
        EndSpan(command, error: null);
        return result;
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        EndSpan(command, error: null);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        EndSpan(command, error: null);
        return ValueTask.FromResult(result);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        EndSpan(command, error: null);
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        EndSpan(command, error: null);
        return ValueTask.FromResult(result);
    }

    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData) =>
        EndSpan(command, eventData.Exception);

    public override Task CommandFailedAsync(
        DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        EndSpan(command, eventData.Exception);
        return Task.CompletedTask;
    }

    public override void CommandCanceled(DbCommand command, CommandEndEventData eventData) =>
        EndSpan(command, new OperationCanceledException());

    public override Task CommandCanceledAsync(
        DbCommand command, CommandEndEventData eventData, CancellationToken cancellationToken = default)
    {
        EndSpan(command, new OperationCanceledException());
        return Task.CompletedTask;
    }

    private void StartSpan(DbCommand command)
    {
        var operation = OperationName(command.CommandText);
        var database = command.Connection?.Database;

        // Keep Activity.Current unchanged: the span is ended from another place in EF Core's code,
        // and the next statement must get the same parent (the HTTP request span), not this span.
        var previous = Activity.Current;
        var span = DatabaseTracing.Source.StartActivity(
            string.IsNullOrEmpty(database) ? operation : $"{operation} {database}",
            ActivityKind.Client);
        Activity.Current = previous;

        // No listener (tracing off): no span and no comment.
        if (span is null)
        {
            return;
        }

        span.SetTag("db.system.name", "postgresql");
        span.SetTag("db.namespace", database);
        span.SetTag("db.operation.name", operation);
        span.SetTag("db.query.text", command.CommandText);
        if (command.Connection is NpgsqlConnection connection)
        {
            span.SetTag("server.address", connection.Host);
            span.SetTag("server.port", connection.Port);
        }

        command.CommandText = SqlComment.Prepend(command.CommandText, span.TraceId, span.SpanId);
        _spans.AddOrUpdate(command, span);
    }

    private void EndSpan(DbCommand command, Exception? error)
    {
        if (!_spans.TryGetValue(command, out var span))
        {
            return;
        }

        _spans.Remove(command);

        if (error is not null)
        {
            span.SetTag("error.type", error.GetType().FullName);
            span.SetStatus(ActivityStatusCode.Error, error.Message);
        }

        var current = Activity.Current;
        span.Stop();
        Activity.Current = current;
    }

    private static string OperationName(string commandText)
    {
        var text = commandText.TrimStart();
        var end = text.IndexOfAny([' ', '\n', '\r', '\t']);
        return (end < 0 ? text : text[..end]).ToUpperInvariant();
    }
}

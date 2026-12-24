namespace PathLens.Application.Abstractions;

/// <summary>
/// An outside source gave no answer: it is down, slow, busy or answered with an error. The client has already logged the
/// cause, so a caller that carries on needs only the message, not a stack trace.
/// A marker, because the exceptions themselves are in Infrastructure.
/// </summary>
public interface IUpstreamFailure;

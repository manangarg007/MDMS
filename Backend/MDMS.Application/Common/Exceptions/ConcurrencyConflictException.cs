namespace MDMS.Application.Common.Exceptions;

public sealed class ConcurrencyConflictException(string resource)
    : Exception($"{resource} changed after it was loaded. Reload the latest data and retry.");

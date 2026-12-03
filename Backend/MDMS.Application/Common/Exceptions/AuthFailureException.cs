namespace MDMS.Application.Common.Exceptions;

public enum AuthFailureReason
{
    UnknownEmail,
    WrongPassword,
    AccountDeactivated,
    TokenNotFound,
    TokenUsed,
    TokenExpired,
    InvalidCurrentPassword
}

public sealed class AuthFailureException : Exception
{
    public AuthFailureReason Reason { get; }
    public string Code { get; }
    public int StatusCode { get; }

    public AuthFailureException(
        AuthFailureReason reason,
        string code,
        int statusCode,
        string message)
        : base(message)
    {
        Reason = reason;
        Code = code;
        StatusCode = statusCode;
    }
}

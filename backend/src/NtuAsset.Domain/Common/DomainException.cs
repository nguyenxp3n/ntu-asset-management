namespace NtuAsset.Domain.Common;

public class DomainException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }

    public DomainException(string errorCode, string message, int statusCode = 422)
        : base(message)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
    }
}

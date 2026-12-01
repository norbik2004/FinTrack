namespace FinTrack.Shared.Abstractions.Exceptions;

public abstract class BusinessException : Exception
{
    protected BusinessException(string message) : base(message)
    {
    }
}

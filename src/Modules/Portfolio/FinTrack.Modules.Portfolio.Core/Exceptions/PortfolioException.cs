using FinTrack.Shared.Abstractions.Exceptions;

namespace FinTrack.Modules.Portfolio.Core.Exceptions;

public sealed class PortfolioException : BusinessException
{
    public PortfolioException(string message) : base(message)
    {
    }
}

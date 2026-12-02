using System.Linq.Expressions;

namespace Bookings.Domain.Common;

public interface ISpecification<T>
{
    Expression<Func<T, bool>> ToExpression();
}

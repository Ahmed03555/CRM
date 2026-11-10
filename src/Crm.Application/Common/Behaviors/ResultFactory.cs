using System.Reflection;
using Crm.Domain.Common;

namespace Crm.Application.Common.Behaviors;

/// <summary>
/// Creates a failed <typeparamref name="TResponse"/> (Result or Result&lt;T&gt;) generically.
/// The reflection lookup happens once per closed type and is cached in a static delegate.
/// </summary>
internal static class ResultFactory<TResponse> where TResponse : Result
{
    private static readonly Func<Error, TResponse> Factory = Build();

    public static TResponse Failure(Error error) => Factory(error);

    private static Func<Error, TResponse> Build()
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return error => (TResponse)Result.Failure(error);
        }

        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var method = typeof(Result)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m is { Name: nameof(Result.Failure), IsGenericMethodDefinition: true })
            .MakeGenericMethod(valueType);

        return method.CreateDelegate<Func<Error, TResponse>>();
    }
}

using Microsoft.AspNetCore.Http.HttpResults;

namespace MarketDunas.Api.Infrastructure.Errors;

/// <summary>Resultado de una operación: el valor o el problema que la impidió.</summary>
public sealed record Outcome<T>(T? Value, ProblemHttpResult? Problem)
    where T : class
{
    public static implicit operator Outcome<T>(T value) => new(value, null);

    public static implicit operator Outcome<T>(ProblemHttpResult problem) => new(null, problem);

    public Outcome<TResult> Map<TResult>(Func<T, TResult> map)
        where TResult : class => new(Value is null ? null : map(Value), Problem);

    public IResult ToOk() => Value is null ? Problem! : TypedResults.Ok(Value);

    public IResult ToCreated(Func<T, string> location) => Value is null ? Problem! : TypedResults.Created(location(Value), Value);
}

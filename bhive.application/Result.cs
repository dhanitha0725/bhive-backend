namespace bhive.application;

public abstract record Result<T> where T : notnull
{
    private Result() { }

    public sealed record Success(T Value) : Result<T>;
    public sealed record Forbidden : Result<T>;
    public sealed record NotFound : Result<T>;
    public sealed record Validation(IDictionary<string, string[]> Errors) : Result<T>;
}

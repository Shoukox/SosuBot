namespace SosuBot.Services.Ai.Tools;

/// <summary>Names a tool for the model and says what it is for. Every <see cref="AiTool{TArgs}" /> carries one.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AiToolAttribute(string name, string description) : Attribute
{
    public string Name { get; } = name;
    public string Description { get; } = description;
}

/// <summary>
///     Arguments with rules a JSON schema cannot express (one of two ids, a range between two fields).
///     <see cref="Validate" /> returns what is wrong, or <c>null</c>.
/// </summary>
public interface IValidatableArguments
{
    string? Validate();
}

/// <summary>A tool the registry can call without knowing its argument type.</summary>
public interface IAiTool
{
    Task<object> RunAsync(object arguments, AiToolContext context, CancellationToken cancellationToken);
}

/// <summary>
///     One tool of Sonya: <typeparamref name="TArgs" /> is a record whose properties are the arguments. The schema
///     the model sees and the parsing come from that record (<see cref="AiToolArguments" />), so they cannot drift.
///     Results are compact objects; "nothing found" is an object with an <c>error</c> field.
/// </summary>
public abstract class AiTool<TArgs> : IAiTool where TArgs : class
{
    Task<object> IAiTool.RunAsync(object arguments, AiToolContext context, CancellationToken cancellationToken) =>
        RunAsync((TArgs)arguments, context, cancellationToken);

    protected abstract Task<object> RunAsync(TArgs args, AiToolContext context, CancellationToken cancellationToken);
}

/// <summary>What the model is told about a tool, read from its type.</summary>
/// <param name="Schema">Strict-mode JSON schema of the arguments.</param>
public sealed record AiToolInfo(string Name, string Description, Type Type, Type ArgumentsType, string Schema)
{
    public static AiToolInfo Of(Type toolType)
    {
        AiToolAttribute attribute = toolType.GetCustomAttributes(typeof(AiToolAttribute), inherit: false)
                                        .OfType<AiToolAttribute>().SingleOrDefault()
                                    ?? throw new InvalidOperationException($"{toolType.Name} has no [AiTool]");
        Type? baseType = toolType.BaseType;
        while (baseType is not null && !(baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(AiTool<>)))
            baseType = baseType.BaseType;
        Type argumentsType = baseType?.GetGenericArguments()[0]
                             ?? throw new InvalidOperationException($"{toolType.Name} is not an AiTool<TArgs>");

        return new AiToolInfo(attribute.Name, attribute.Description, toolType, argumentsType,
            AiToolArguments.Schema(argumentsType));
    }
}

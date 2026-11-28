using System.Reflection;

namespace MediaScout.TestServices;

/// <summary>
/// Stands in for a service interface: every call returns a completed task or the default value, so nothing touches the network,
/// unless a handler supplies a value for that call (by method name), which is then returned as the result.
/// </summary>
internal class FakeService : DispatchProxy
{
    private Func<string, object?[], object?>? _handler;

    public static T Create<T>() where T : class => Create<T, FakeService>();

    /// <summary>A stand-in whose handler may answer a call (return the value the method would produce) or return null to get the default.</summary>
    public static T Create<T>(Func<string, object?[], object?> handler) where T : class
    {
        T proxy = Create<T, FakeService>();
        ((FakeService)(object)proxy)._handler = handler;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        Type returnType = targetMethod!.ReturnType;
        object? answer = _handler?.Invoke(targetMethod.Name, args ?? []);
        if (returnType == typeof(Task))
        {
            return Task.CompletedTask;
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            Type result = returnType.GetGenericArguments()[0];
            object? value = answer ?? (result.IsValueType ? Activator.CreateInstance(result) : null);
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(result).Invoke(null, [value]);
        }

        return answer ?? (returnType.IsValueType && returnType != typeof(void) ? Activator.CreateInstance(returnType) : null);
    }
}

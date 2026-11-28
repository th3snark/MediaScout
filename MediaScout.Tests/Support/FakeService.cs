using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace MediaScout.Tests.Support;

/// <summary>
/// Stands in for a service interface: every call returns a completed task (for async methods) or the default value, so a
/// dialog can be built and shown without network access. Code that dereferences a default result fails, so only use it
/// where the dialog ignores the service or the failure is contained.
/// </summary>
internal class FakeService : DispatchProxy
{
    private readonly Dictionary<string, object?> _results = [];

    public static T Create<T>() where T : class => Create<T, FakeService>();

    /// <summary>
    /// Like <see cref="Create{T}()"/>, but the named members return the given value instead of the default - e.g.
    /// ("TryBeginOperation", true) or ("get_Threads", new Collection&lt;...&gt;()). A property getter is "get_Name".
    /// </summary>
    public static T Create<T>(params (string Member, object? Value)[] results) where T : class
    {
        T proxy = Create<T, FakeService>();
        FakeService fake = (FakeService)(object)proxy;
        foreach ((string member, object? value) in results)
        {
            fake._results[member] = value;
        }

        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (_results.TryGetValue(targetMethod!.Name, out object? configured))
        {
            return configured is Func<object?[], object?> compute ? compute(args ?? []) : configured;
        }

        Type returnType = targetMethod!.ReturnType;
        if (returnType == typeof(Task))
        {
            return Task.CompletedTask;
        }

        if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
        {
            Type result = returnType.GetGenericArguments()[0];
            object? value = result.IsValueType ? Activator.CreateInstance(result) : null;
            return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(result).Invoke(null, [value]);
        }

        return returnType.IsValueType && returnType != typeof(void) ? Activator.CreateInstance(returnType) : null;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Xunit;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class FactAttribute : Attribute
{
}

public static class Assert
{
    public static void NotNull(object? value)
    {
        if (value is null)
            throw new Exception("Assert.NotNull failed: value was null.");
    }

    public static void True(bool condition, string? message = null)
    {
        if (!condition)
            throw new Exception(message ?? "Assert.True failed.");
    }

    public static void False(bool condition, string? message = null)
    {
        if (condition)
            throw new Exception(message ?? "Assert.False failed.");
    }

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Assert.Equal failed. Expected: <{expected}>, Actual: <{actual}>");
    }

    public static void Equal(double expected, double actual, int precision)
    {
        if (Math.Round(expected, precision) != Math.Round(actual, precision))
            throw new Exception($"Assert.Equal(double) failed. Expected: <{expected}>, Actual: <{actual}>");
    }

    public static T Single<T>(IEnumerable<T> collection)
    {
        var list = collection.ToList();
        if (list.Count != 1)
            throw new Exception($"Assert.Single failed. Expected 1 item, found {list.Count}.");
        return list[0];
    }

    public static void Contains(string expectedSubstring, string actualString)
    {
        if (actualString is null || !actualString.Contains(expectedSubstring, StringComparison.Ordinal))
            throw new Exception($"Assert.Contains failed. '{expectedSubstring}' not found in '{actualString}'.");
    }

    public static void Contains<T>(IEnumerable<T> collection, Predicate<T> filter)
    {
        foreach (var item in collection)
        {
            if (filter(item)) return;
        }
        throw new Exception("Assert.Contains(predicate) failed: no matching element found.");
    }
}

public static class TestRunnerProgram
{
    public static async Task<int> Main(string[] args)
    {
        Console.WriteLine("====================================================");
        Console.WriteLine(" MemoCounter.Core.Tests - Automated xUnit Test Suite");
        Console.WriteLine("====================================================");

        var assembly = Assembly.GetExecutingAssembly();
        var testTypes = assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.GetMethods().Any(m => m.GetCustomAttribute<FactAttribute>() != null))
            .OrderBy(t => t.Name)
            .ToList();

        int passed = 0;
        int failed = 0;

        foreach (var type in testTypes)
        {
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.GetCustomAttribute<FactAttribute>() != null)
                .OrderBy(m => m.Name)
                .ToList();

            foreach (var method in methods)
            {
                var testName = $"{type.Name}.{method.Name}";
                object? instance = null;
                try
                {
                    instance = Activator.CreateInstance(type);
                    var result = method.Invoke(instance, null);
                    if (result is Task task)
                    {
                        await task.ConfigureAwait(false);
                    }
                    Console.WriteLine($"  [PASS] {testName}");
                    passed++;
                }
                catch (Exception ex)
                {
                    var actualEx = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                    Console.WriteLine($"  [FAIL] {testName}");
                    Console.WriteLine($"         {actualEx.GetType().Name}: {actualEx.Message}");
                    failed++;
                }
                finally
                {
                    if (instance is IDisposable disp)
                    {
                        try { disp.Dispose(); } catch { }
                    }
                }
            }
        }

        Console.WriteLine("----------------------------------------------------");
        Console.WriteLine($"Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
        Console.WriteLine("====================================================");
        return failed == 0 ? 0 : 1;
    }
}
